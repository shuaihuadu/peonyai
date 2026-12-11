// Copyright (c) ShuaiHua Du. All rights reserved.

namespace PeonyAI;

/// <summary>定时任务配置与手动执行服务。</summary>
/// <param name="store">定时任务仓储。</param>
/// <param name="executor">计划执行器。</param>
public sealed class ScheduleService(IScheduleRepository store, ScheduleExecutor executor)
{
    /// <inheritdoc cref="IScheduleRepository.ListSchedulesAsync" />
    public Task<IReadOnlyList<ScheduleDefinition>> ListAsync(CancellationToken ct) => store.ListSchedulesAsync(ct);

    /// <summary>创建或保存定时任务。</summary>
    /// <param name="schedule">计划配置。</param>
    /// <param name="ct">取消令牌。</param>
    /// <returns>保存后的配置。</returns>
    public Task<ScheduleDefinition> SaveAsync(ScheduleDefinition schedule, CancellationToken ct)
    {
        ArgumentNullException.ThrowIfNull(schedule);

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
        return store.UpsertScheduleAsync(normalized, ct);
    }

    /// <inheritdoc cref="IScheduleRepository.DeleteScheduleAsync" />
    public Task<bool> DeleteAsync(string id, CancellationToken ct) => store.DeleteScheduleAsync(id, ct);

    /// <summary>执行指定定时任务。</summary>
    /// <param name="id">计划标识。</param>
    /// <param name="ct">取消令牌。</param>
    /// <returns>执行记录；计划不存在时为 null。</returns>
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
}
