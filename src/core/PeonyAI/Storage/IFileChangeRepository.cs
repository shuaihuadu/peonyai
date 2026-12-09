// Copyright (c) ShuaiHua Du. All rights reserved.

namespace PeonyAI.Storage;

/// <summary>任务文件变更与备份快照仓储契约。</summary>
public interface IFileChangeRepository
{
    /// <inheritdoc cref="PeonySqliteStore.RecordFileChangeAsync" />
    Task<FileChangeRecord> RecordFileChangeAsync(FileChangeRecord record, CancellationToken cancellationToken = default);

    /// <inheritdoc cref="PeonySqliteStore.ListFileChangesAsync" />
    Task<IReadOnlyList<FileChangeRecord>> ListFileChangesAsync(Guid taskId, CancellationToken cancellationToken = default);

    /// <inheritdoc cref="PeonySqliteStore.MarkFileChangeRestoredAsync" />
    Task<bool> MarkFileChangeRestoredAsync(Guid changeId, CancellationToken cancellationToken = default);
}
