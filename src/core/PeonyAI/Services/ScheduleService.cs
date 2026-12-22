// Copyright (c) ShuaiHua Du. All rights reserved.

using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Logging.Abstractions;

namespace PeonyAI;

/// <summary>
/// 管理定时计划并支持手动执行。
/// </summary>
/// <param name="store">定时任务仓储。</param>
/// <param name="executor">计划执行器。</param>
/// <param name="logger">记录计划配置变更。</param>
public sealed class ScheduleService(IScheduleRepository store, ScheduleExecutor executor, ILogger<ScheduleService> logger)
{
    /// <summary>
    /// 创建不输出运行日志的定时计划服务。
    /// </summary>
    /// <param name="store">定时任务仓储。</param>
    /// <param name="executor">计划执行器。</param>
    public ScheduleService(IScheduleRepository store, ScheduleExecutor executor)
        : this(store, executor, NullLogger<ScheduleService>.Instance)
    {
    }

    /// <inheritdoc cref="IScheduleRepository.ListSchedulesAsync" />
    public Task<IReadOnlyList<ScheduleDefinition>> ListAsync(CancellationToken ct) => store.ListSchedulesAsync(ct);

    /// <summary>
    /// 校验并保存定时计划。
    /// </summary>
    /// <param name="schedule">计划配置。</param>
    /// <param name="ct">取消令牌。</param>
    /// <returns>保存后的配置。</returns>
    /// <remarks>没有提供时区时使用本机时区。无法识别的时区和无效的触发规则不会保存。</remarks>
    public Task<ScheduleDefinition> SaveAsync(ScheduleDefinition schedule, CancellationToken ct)
    {
        ArgumentNullException.ThrowIfNull(schedule);
        if (!IsValidTrigger(schedule.Trigger))
        {
            throw new OperationValidationException(PeonyErrors.InvalidScheduleTrigger, "Invalid schedule trigger.", nameof(schedule));
        }

        string timeZoneId;
        if (string.IsNullOrWhiteSpace(schedule.TimeZoneId))
        {
            timeZoneId = TimeZoneResolver.GetLocalIanaId();
        }
        else if (TimeZoneResolver.IsValidTimeZoneId(schedule.TimeZoneId))
        {
            timeZoneId = TimeZoneResolver.ToIanaId(TimeZoneResolver.ResolveTimeZone(schedule.TimeZoneId));
        }
        else
        {
            throw new OperationValidationException(PeonyErrors.UnsupportedTimeZone, "Unsupported time zone identifier.", nameof(schedule));
        }

        ScheduleDefinition normalized = schedule with
        {
            Id = string.IsNullOrWhiteSpace(schedule.Id) ? $"sch-{Guid.CreateVersion7():N}" : schedule.Id,
            TimeZoneId = timeZoneId,
        };
        return this.SaveConfigurationAsync(normalized, ct);
    }

    /// <inheritdoc cref="IScheduleRepository.DeleteScheduleAsync" />
    public async Task<bool> DeleteAsync(string id, CancellationToken ct)
    {
        bool deleted = await store.DeleteScheduleAsync(id, ct).ConfigureAwait(false);
        if (deleted)
        {
            logger.LogInformation("Schedule {ScheduleId} configuration was deleted.", id);
        }

        return deleted;
    }

    /// <summary>
    /// 手动执行指定定时计划并等待结果。
    /// </summary>
    /// <param name="id">计划标识。</param>
    /// <param name="ct">取消令牌。</param>
    /// <returns>执行记录；计划不存在时为 null。</returns>
    /// <remarks>停用计划只影响自动触发，不阻止手动执行。</remarks>
    public async Task<ScheduleRunRecord?> RunAsync(string id, CancellationToken ct)
    {
        IReadOnlyList<ScheduleDefinition> schedules = await store.ListSchedulesAsync(ct).ConfigureAwait(false);
        ScheduleDefinition? target = schedules.FirstOrDefault(s => string.Equals(s.Id, id, StringComparison.OrdinalIgnoreCase));
        return target is null ? null : await executor.ExecuteAsync(target, ct).ConfigureAwait(false);
    }

    /// <summary>读取最近 50 条执行记录。</summary>
    /// <param name="ct">取消令牌。</param>
    /// <returns>执行记录列表。</returns>
    public Task<IReadOnlyList<ScheduleRunRecord>> ListRunsAsync(CancellationToken ct) => store.ListScheduleRunsAsync(50, ct);

    /// <inheritdoc cref="ScheduleExecutor.ListActiveRuns" />
    public IReadOnlyList<ScheduleRunRecord> ListActiveRuns() => executor.ListActiveRuns();

    private async Task<ScheduleDefinition> SaveConfigurationAsync(ScheduleDefinition schedule, CancellationToken cancellationToken = default)
    {
        ScheduleDefinition saved = await store.UpsertScheduleAsync(schedule, cancellationToken).ConfigureAwait(false);
        logger.LogInformation("Schedule {ScheduleId} configuration was saved; enabled: {Enabled}.", saved.Id, saved.Enabled);
        return saved;
    }

    private static bool IsValidTrigger(ScheduleTrigger? trigger)
    {
        if (trigger is null)
        {
            return false;
        }

        if (trigger.Kind == ScheduleTriggerKind.Interval)
        {
            return trigger.StartAt is DateTimeOffset start && start.UtcTicks % TimeSpan.TicksPerMinute == 0
                && trigger.IntervalMinutes is > 0
                && trigger is { Time: null, Date: null, Weekdays: null, DayOfMonth: null };
        }

        if (trigger.Time is not TimeOnly time || time.Ticks % TimeSpan.TicksPerMinute != 0
            || trigger.StartAt is not null || trigger.IntervalMinutes is not null)
        {
            return false;
        }

        return trigger.Kind switch
        {
            ScheduleTriggerKind.Once => trigger is { Date: not null, Weekdays: null, DayOfMonth: null },
            ScheduleTriggerKind.Daily => trigger is { Date: null, Weekdays: null, DayOfMonth: null },
            ScheduleTriggerKind.Weekly => trigger is { Date: null, Weekdays: { Length: >= 1 and <= 7 } weekdays, DayOfMonth: null }
                && weekdays.All(Enum.IsDefined) && weekdays.Distinct().Count() == weekdays.Length,
            ScheduleTriggerKind.Monthly => trigger is { Date: null, Weekdays: null, DayOfMonth: >= 1 and <= 31 },
            _ => false,
        };
    }
}
