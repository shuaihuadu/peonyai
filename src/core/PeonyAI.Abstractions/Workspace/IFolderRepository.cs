// Copyright (c) ShuaiHua Du. All rights reserved.

namespace PeonyAI;

/// <summary>工作区绑定文件夹仓储契约。</summary>
public interface IFolderRepository
{
    /// <summary>列出所有已绑定的本地文件夹。</summary>
    /// <param name="cancellationToken">取消令牌。</param>
    /// <returns>文件夹列表。</returns>
    Task<IReadOnlyList<FolderInfo>> ListFoldersAsync(CancellationToken cancellationToken = default);

    /// <summary>按标识查询单个文件夹。</summary>
    /// <param name="folderId">文件夹标识。</param>
    /// <param name="cancellationToken">取消令牌。</param>
    /// <returns>找到的文件夹，不存在时返回 <see langword="null"/>。</returns>
    Task<FolderInfo?> GetFolderAsync(Guid folderId, CancellationToken cancellationToken = default);

    /// <summary>按路径绑定或更新本地文件夹。</summary>
    /// <param name="path">本地文件夹路径。</param>
    /// <param name="name">可选显示名称。</param>
    /// <param name="cancellationToken">取消令牌。</param>
    /// <returns>保存后的文件夹信息。</returns>
    Task<FolderInfo> UpsertFolderAsync(string path, string? name = null, CancellationToken cancellationToken = default);

    /// <summary>删除指定绑定文件夹。</summary>
    /// <param name="folderId">文件夹标识。</param>
    /// <param name="cancellationToken">取消令牌。</param>
    /// <returns>是否删除了记录。</returns>
    Task<bool> DeleteFolderAsync(Guid folderId, CancellationToken cancellationToken = default);
}
