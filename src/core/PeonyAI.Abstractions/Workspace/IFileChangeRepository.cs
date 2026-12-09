// Copyright (c) ShuaiHua Du. All rights reserved.

namespace PeonyAI;

/// <summary>任务文件变更与备份快照仓储契约。</summary>
public interface IFileChangeRepository
{
    /// <summary>写入一条文件变更与备份记录。</summary>
    /// <param name="record">文件变更记录。</param>
    /// <param name="cancellationToken">取消令牌。</param>
    /// <returns>保存后的记录。</returns>
    Task<FileChangeRecord> RecordFileChangeAsync(FileChangeRecord record, CancellationToken cancellationToken = default);

    /// <summary>列出指定任务的全部文件变更记录。</summary>
    /// <param name="taskId">任务标识。</param>
    /// <param name="cancellationToken">取消令牌。</param>
    /// <returns>文件变更列表。</returns>
    Task<IReadOnlyList<FileChangeRecord>> ListFileChangesAsync(Guid taskId, CancellationToken cancellationToken = default);

    /// <summary>将指定文件变更记录标记为已恢复。</summary>
    /// <param name="changeId">变更记录标识。</param>
    /// <param name="cancellationToken">取消令牌。</param>
    /// <returns>是否更新了记录。</returns>
    Task<bool> MarkFileChangeRestoredAsync(Guid changeId, CancellationToken cancellationToken = default);
}
