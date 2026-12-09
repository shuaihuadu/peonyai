// Copyright (c) ShuaiHua Du. All rights reserved.

namespace PeonyAI.Storage;

/// <summary>工作区绑定文件夹仓储契约。</summary>
public interface IFolderRepository
{
    /// <inheritdoc cref="PeonySqliteStore.ListFoldersAsync" />
    Task<IReadOnlyList<FolderInfo>> ListFoldersAsync(CancellationToken cancellationToken = default);

    /// <inheritdoc cref="PeonySqliteStore.GetFolderAsync" />
    Task<FolderInfo?> GetFolderAsync(Guid folderId, CancellationToken cancellationToken = default);

    /// <inheritdoc cref="PeonySqliteStore.UpsertFolderAsync" />
    Task<FolderInfo> UpsertFolderAsync(string path, string? name = null, CancellationToken cancellationToken = default);

    /// <inheritdoc cref="PeonySqliteStore.DeleteFolderAsync" />
    Task<bool> DeleteFolderAsync(Guid folderId, CancellationToken cancellationToken = default);
}
