// Copyright (c) ShuaiHua Du. All rights reserved.

using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Logging.Abstractions;

namespace PeonyAI;

/// <summary>
/// 每 30 秒检查一次定时计划，按分钟判断计划是否到期。
/// </summary>
/// <param name="store">定时任务仓储。</param>
/// <param name="executor">单次定时任务执行器。</param>
/// <param name="timeProvider">可选时钟提供器；为空时使用系统时钟 <see cref="TimeProvider.System"/>。</param>
/// <param name="logger">运行日志；为空时不输出日志。</param>
public sealed class ScheduleRunnerService(
    IScheduleRepository store,
    ScheduleExecutor executor,
    TimeProvider? timeProvider = null,
    ILogger<ScheduleRunnerService>? logger = null) : BackgroundService
{
    private readonly TimeProvider _timeProvider = timeProvider ?? TimeProvider.System;
    private readonly ILogger<ScheduleRunnerService> _logger = logger ?? NullLogger<ScheduleRunnerService>.Instance;
    private readonly ConcurrentDictionary<string, long> _lastTriggeredMinute = new(StringComparer.OrdinalIgnoreCase);
    private DateTimeOffset _runningSince;

    /// <summary>
    /// 创建不输出运行日志的调度服务。
    /// </summary>
    /// <param name="store">定时任务仓储。</param>
    /// <param name="executor">单次定时任务执行器。</param>
    /// <param name="timeProvider">时钟提供器；为空时使用系统时钟。</param>
    public ScheduleRunnerService(IScheduleRepository store, ScheduleExecutor executor, TimeProvider? timeProvider)
        : this(store, executor, timeProvider, logger: null)
    {
    }

    /// <inheritdoc />
    protected override async Task ExecuteAsync(CancellationToken stoppingToken)
    {
        this._runningSince = this._timeProvider.GetUtcNow();
        using PeriodicTimer timer = new(TimeSpan.FromSeconds(30), this._timeProvider);
        bool pollFailed = false;
        while (!stoppingToken.IsCancellationRequested)
        {
            try
            {
                await this.TickAsync(this._timeProvider.GetUtcNow(), stoppingToken).ConfigureAwait(false);
                pollFailed = false;
            }
            catch (OperationCanceledException) when (stoppingToken.IsCancellationRequested)
            {
                break;
            }
            catch (Exception exception)
            {
                if (!pollFailed)
                {
                    this._logger.LogWarning("Schedule polling failed and will continue at the next check: {ErrorType}.", exception.GetType().Name);
                    pollFailed = true;
                }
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
    /// 检查给定时间点，并在后台启动本分钟尚未触发的到期计划。
    /// </summary>
    /// <param name="now">用于判断是否到期的时间点，可以带任意时区偏移。</param>
    /// <param name="cancellationToken">取消令牌。</param>
    /// <returns>本次启动的计划标识，不代表执行成功。</returns>
    /// <remarks>
    /// 日历计划按各自时区判断；夏令时回拨时，只匹配重复的本地分钟第一次出现的时刻。
    /// 间隔计划按实际经过的分钟数判断，不受时钟回拨影响。
    /// </remarks>
    public async Task<IReadOnlyList<string>> TickAsync(DateTimeOffset now, CancellationToken cancellationToken = default)
    {
        DateTimeOffset utcNow = now.ToUniversalTime();
        long minuteKey = utcNow.Ticks / TimeSpan.TicksPerMinute;
        IReadOnlyList<ScheduleDefinition> schedules = await store.ListSchedulesAsync(cancellationToken).ConfigureAwait(false);
        List<string> triggered = [];

        foreach (ScheduleDefinition schedule in schedules.Where(static s => s.Enabled))
        {
            TimeZoneInfo targetZone = TimeZoneResolver.ResolveTimeZone(schedule.TimeZoneId);
            if (!ScheduleTriggerMatcher.IsDueAt(schedule.Trigger, targetZone, utcNow, this._runningSince))
            {
                continue;
            }

            if (this._lastTriggeredMinute.TryGetValue(schedule.Id, out long previous) && previous >= minuteKey)
            {
                continue;
            }

            this._lastTriggeredMinute[schedule.Id] = minuteKey;
            triggered.Add(schedule.Id);
            _ = Task.Run(() => this.ExecuteScheduledRunAsync(schedule, cancellationToken), CancellationToken.None);
        }

        return triggered;
    }

    private async Task ExecuteScheduledRunAsync(ScheduleDefinition schedule, CancellationToken cancellationToken = default)
    {
        try
        {
            await executor.ExecuteAsync(schedule, cancellationToken).ConfigureAwait(false);
        }
        catch (OperationCanceledException) when (cancellationToken.IsCancellationRequested)
        {
        }
        catch (Exception exception)
        {
            this._logger.LogError("Scheduled execution for {ScheduleId} failed unexpectedly: {ErrorType}.", schedule.Id, exception.GetType().Name);
        }
    }
}
