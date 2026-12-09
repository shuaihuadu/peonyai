// Copyright (c) ShuaiHua Du. All rights reserved.

namespace PeonyAI.Storage;

/// <summary>定时任务与执行历史仓储契约。</summary>
public interface IScheduleRepository
{
    /// <inheritdoc cref="PeonySqliteStore.ListSchedulesAsync" />
    Task<IReadOnlyList<ScheduleDefinition>> ListSchedulesAsync(CancellationToken cancellationToken = default);

    /// <inheritdoc cref="PeonySqliteStore.UpsertScheduleAsync" />
    Task<ScheduleDefinition> UpsertScheduleAsync(ScheduleDefinition schedule, CancellationToken cancellationToken = default);

    /// <inheritdoc cref="PeonySqliteStore.DeleteScheduleAsync" />
    Task<bool> DeleteScheduleAsync(string id, CancellationToken cancellationToken = default);

    /// <inheritdoc cref="PeonySqliteStore.RecordScheduleRunAsync" />
    Task<ScheduleRunRecord> RecordScheduleRunAsync(string scheduleId, string status, string summary, CancellationToken cancellationToken = default);

    /// <inheritdoc cref="PeonySqliteStore.ListScheduleRunsAsync" />
    Task<IReadOnlyList<ScheduleRunRecord>> ListScheduleRunsAsync(int limit = 50, CancellationToken cancellationToken = default);
}
