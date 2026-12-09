// Copyright (c) ShuaiHua Du. All rights reserved.

namespace PeonyAI.Storage;

/// <summary>任务记录仓储契约。</summary>
public interface ITaskRepository
{
    /// <inheritdoc cref="PeonySqliteStore.ListTasksAsync" />
    Task<IReadOnlyList<TaskRecord>> ListTasksAsync(CancellationToken cancellationToken = default);

    /// <inheritdoc cref="PeonySqliteStore.GetTaskAsync" />
    Task<TaskRecord?> GetTaskAsync(Guid taskId, CancellationToken cancellationToken = default);

    /// <inheritdoc cref="PeonySqliteStore.CreateTaskAsync" />
    Task<TaskRecord> CreateTaskAsync(Guid folderId, string title, string agentId, ExecutionMode executionMode, CancellationToken cancellationToken = default);

    /// <inheritdoc cref="PeonySqliteStore.UpdateTaskStateAsync" />
    Task UpdateTaskStateAsync(Guid taskId, string status, string? externalSessionId = null, CancellationToken cancellationToken = default);
}
