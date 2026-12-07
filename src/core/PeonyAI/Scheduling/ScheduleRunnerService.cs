// Copyright (c) ShuaiHua Du. All rights reserved.

using System.Collections.Concurrent;
using PeonyAI.Abstractions.Extensions;
using PeonyAI.Storage;

namespace PeonyAI.Scheduling;

/// <summary>
/// 后台定时任务调度宿主服务，按分钟轮询检查到期计划并触发执行。
/// </summary>
/// <param name="store">本地 SQLite 存储。</param>
/// <param name="executor">单次定时任务执行器。</param>
public sealed class ScheduleRunnerService(
    PeonySqliteStore store,
    ScheduleExecutor executor) : BackgroundService
{
    private readonly ConcurrentDictionary<string, string> _lastTriggeredMinute = new(StringComparer.OrdinalIgnoreCase);

    /// <inheritdoc />
    protected override async Task ExecuteAsync(CancellationToken stoppingToken)
    {
        using PeriodicTimer timer = new(TimeSpan.FromSeconds(30));
        while (!stoppingToken.IsCancellationRequested)
        {
            try
            {
                await this.TickAsync(DateTimeOffset.Now, stoppingToken).ConfigureAwait(false);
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
    /// 按给定本地时间执行一次调度检查，触发所有到期且本分钟尚未执行的计划。
    /// </summary>
    /// <param name="nowLocal">当前本地时间。</param>
    /// <param name="cancellationToken">取消令牌。</param>
    /// <returns>异步任务。</returns>
    public async Task TickAsync(DateTimeOffset nowLocal, CancellationToken cancellationToken = default)
    {
        string minuteKey = nowLocal.ToString("yyyy-MM-dd HH:mm", System.Globalization.CultureInfo.InvariantCulture);
        IReadOnlyList<ScheduleDefinition> schedules = await store.ListSchedulesAsync(cancellationToken).ConfigureAwait(false);

        foreach (ScheduleDefinition schedule in schedules.Where(static s => s.Enabled))
        {
            if (!ScheduleCadenceMatcher.IsDueAt(schedule.Cadence, nowLocal))
            {
                continue;
            }

            if (this._lastTriggeredMinute.TryGetValue(schedule.Id, out string? previous)
                && string.Equals(previous, minuteKey, StringComparison.Ordinal))
            {
                continue;
            }

            this._lastTriggeredMinute[schedule.Id] = minuteKey;
            _ = Task.Run(() => executor.ExecuteAsync(schedule, cancellationToken), CancellationToken.None);
        }
    }
}
