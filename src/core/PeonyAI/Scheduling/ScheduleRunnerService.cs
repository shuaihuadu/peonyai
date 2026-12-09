// Copyright (c) ShuaiHua Du. All rights reserved.

namespace PeonyAI;

/// <summary>
/// 后台定时任务调度宿主服务，按分钟轮询检查到期计划并按每条计划自身的 IANA 时区触发执行。
/// </summary>
/// <param name="store">定时任务仓储。</param>
/// <param name="executor">单次定时任务执行器。</param>
/// <param name="timeProvider">可选时钟提供器；为空时使用系统时钟 <see cref="TimeProvider.System"/>。</param>
public sealed class ScheduleRunnerService(
    IScheduleRepository store,
    ScheduleExecutor executor,
    TimeProvider? timeProvider = null) : BackgroundService
{
    private readonly TimeProvider _timeProvider = timeProvider ?? TimeProvider.System;
    private readonly ConcurrentDictionary<string, string> _lastTriggeredMinute = new(StringComparer.OrdinalIgnoreCase);

    /// <inheritdoc />
    protected override async Task ExecuteAsync(CancellationToken stoppingToken)
    {
        using PeriodicTimer timer = new(TimeSpan.FromSeconds(30));
        while (!stoppingToken.IsCancellationRequested)
        {
            try
            {
                await this.TickAsync(this._timeProvider.GetUtcNow(), stoppingToken).ConfigureAwait(false);
            }
            catch (OperationCanceledException) when (stoppingToken.IsCancellationRequested)
            {
                break;
            }
            catch (Exception)
            {
                // Keep background scheduler alive across transient errors.
            }

            try
            {
                await timer.WaitForNextTickAsync(stoppingToken).ConfigureAwait(false);
            }
            catch (OperationCanceledException)
            {
                break;
            }
        }
    }

    /// <summary>
    /// 按给定时间点执行一次调度检查，按各计划配置的 IANA 时区换算墙上时间，触发所有到期且本分钟尚未执行的计划。
    /// 在夏令时回拨（重复同一本地分钟）场景下，同一本地日历分钟仅触发一次。
    /// </summary>
    /// <param name="now">当前时间（任意时区偏移，内部统一换算至 UTC 再投影到各计划时区）。</param>
    /// <param name="cancellationToken">取消令牌。</param>
    /// <returns>本次新触发执行的计划标识列表。</returns>
    public async Task<IReadOnlyList<string>> TickAsync(DateTimeOffset now, CancellationToken cancellationToken = default)
    {
        DateTimeOffset utcNow = now.ToUniversalTime();
        IReadOnlyList<ScheduleDefinition> schedules = await store.ListSchedulesAsync(cancellationToken).ConfigureAwait(false);
        List<string> triggered = [];

        foreach (ScheduleDefinition schedule in schedules.Where(static s => s.Enabled))
        {
            TimeZoneInfo targetZone = TimeZoneResolver.ResolveTimeZone(schedule.TimeZoneId);
            DateTimeOffset scheduleLocalTime = TimeZoneInfo.ConvertTime(utcNow, targetZone);
            if (!ScheduleCadenceMatcher.IsDueAt(schedule.Cadence, scheduleLocalTime))
            {
                continue;
            }

            string zoneId = TimeZoneResolver.ToIanaId(targetZone);
            string minuteKey = $"{zoneId}|{scheduleLocalTime.ToString("yyyy-MM-dd HH:mm", CultureInfo.InvariantCulture)}";
            if (this._lastTriggeredMinute.TryGetValue(schedule.Id, out string? previous)
                && string.Equals(previous, minuteKey, StringComparison.Ordinal))
            {
                continue;
            }

            this._lastTriggeredMinute[schedule.Id] = minuteKey;
            triggered.Add(schedule.Id);
            _ = Task.Run(() => executor.ExecuteAsync(schedule, cancellationToken), CancellationToken.None);
        }

        return triggered;
    }
}
