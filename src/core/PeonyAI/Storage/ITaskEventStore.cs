// Copyright (c) ShuaiHua Du. All rights reserved.

namespace PeonyAI.Storage;

/// <summary>任务事件流持久化契约。</summary>
public interface ITaskEventStore
{
    /// <inheritdoc cref="PeonySqliteStore.AppendTaskEventAsync" />
    Task<TaskEventRecord> AppendTaskEventAsync(Guid taskId, string eventType, string payloadJson, CancellationToken cancellationToken = default);

    /// <inheritdoc cref="PeonySqliteStore.ListTaskEventsAsync" />
    Task<IReadOnlyList<TaskEventRecord>> ListTaskEventsAsync(Guid taskId, long afterSeq = 0, CancellationToken cancellationToken = default);
}
