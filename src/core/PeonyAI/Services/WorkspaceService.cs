// Copyright (c) ShuaiHua Du. All rights reserved.

namespace PeonyAI;

/// <summary>工作空间设置、用户身份和目录管理。</summary>
/// <param name="profiles">用户身份仓储。</param>
/// <param name="folders">文件夹仓储。</param>
/// <param name="settings">应用设置存储。</param>
public sealed class WorkspaceService(IProfileRepository profiles, IFolderRepository folders, IAppSettingsStore settings) : IDisposable
{
    private readonly SemaphoreSlim _profileUpdateLock = new(1, 1);

    /// <inheritdoc cref="IProfileRepository.ListProfilesAsync" />
    public Task<IReadOnlyList<UserProfile>> ListProfilesAsync(CancellationToken ct) => profiles.ListProfilesAsync(ct);

    /// <summary>保存用户身份。</summary>
    /// <param name="id">身份标识。</param>
    /// <param name="profile">身份信息。</param>
    /// <param name="ct">取消令牌。</param>
    /// <returns>保存后的身份。</returns>
    public async Task<UserProfile> UpdateProfileAsync(string id, UserProfile profile, CancellationToken ct)
    {
        ArgumentNullException.ThrowIfNull(profile);
        await this._profileUpdateLock.WaitAsync(ct).ConfigureAwait(false);
        try
        {
            UserProfile updated = profile with { Id = id, UpdatedAt = DateTimeOffset.UtcNow };
            List<UserProfile> changes = [];
            if (updated.IsActive)
            {
                IReadOnlyList<UserProfile> existing = await profiles.ListProfilesAsync(ct).ConfigureAwait(false);
                changes.AddRange(existing.Where(item => item.IsActive && item.Id != id).Select(item => item with { IsActive = false }));
            }

            changes.Add(updated);
            IReadOnlyList<UserProfile> saved = await profiles.UpsertProfilesAsync(changes, ct).ConfigureAwait(false);
            return saved[^1];
        }
        finally
        {
            this._profileUpdateLock.Release();
        }
    }

    /// <summary>恢复默认工作空间目录。</summary>
    /// <param name="ct">取消令牌。</param>
    /// <returns>存在的默认目录，否则为 null。</returns>
    public async Task<FolderInfo?> GetDefaultWorkspaceAsync(CancellationToken ct)
    {
        string? raw = await settings.GetSettingAsync("default_workspace", ct).ConfigureAwait(false);
        if (string.IsNullOrWhiteSpace(raw))
        {
            return null;
        }

        try
        {
            using JsonDocument doc = JsonDocument.Parse(raw);
            string? folderIdStr = doc.RootElement.TryGetProperty("folderId", out JsonElement idProp) ? idProp.GetString() : null;
            if (Guid.TryParse(folderIdStr, out Guid folderId))
            {
                FolderInfo? folder = await folders.GetFolderAsync(folderId, ct).ConfigureAwait(false);
                if (folder is not null && Directory.Exists(folder.Path))
                {
                    return folder;
                }
            }

            string? savedPath = doc.RootElement.TryGetProperty("path", out JsonElement pathProp) ? pathProp.GetString() : null;
            if (!string.IsNullOrWhiteSpace(savedPath) && Directory.Exists(savedPath))
            {
                return await this.SaveFolderAsync(savedPath, null, ct).ConfigureAwait(false);
            }
        }
        catch (JsonException)
        {
            // Ignore malformed workspace setting.
        }

        return null;
    }

    /// <summary>保存或清除默认工作空间。</summary>
    /// <param name="path">目录路径。</param>
    /// <param name="ct">取消令牌。</param>
    /// <returns>目录或失败原因。</returns>
    public async Task<OperationResult<FolderInfo>> SetDefaultWorkspaceAsync(string? path, CancellationToken ct)
    {
        if (string.IsNullOrWhiteSpace(path))
        {
            await settings.SetSettingAsync("default_workspace", "{}", ct).ConfigureAwait(false);
            return new(null);
        }

        string fullPath = Path.GetFullPath(path.Trim());
        if (!Directory.Exists(fullPath))
        {
            return new(null, "Target directory does not exist.");
        }

        FolderInfo folder = await this.SaveFolderAsync(fullPath, null, ct).ConfigureAwait(false);
        string payload = JsonSerializer.Serialize(new { folderId = folder.Id.ToString("D"), path = folder.Path });
        await settings.SetSettingAsync("default_workspace", payload, ct).ConfigureAwait(false);
        return new(folder);
    }

    /// <inheritdoc cref="IFolderRepository.ListFoldersAsync" />
    public Task<IReadOnlyList<FolderInfo>> ListFoldersAsync(CancellationToken ct) => folders.ListFoldersAsync(ct);

    /// <summary>注册现有目录。</summary>
    /// <param name="path">目录路径。</param>
    /// <param name="name">显示名称。</param>
    /// <param name="ct">取消令牌。</param>
    /// <returns>保存后的目录或失败原因。</returns>
    public async Task<OperationResult<FolderInfo>> CreateFolderAsync(string path, string? name, CancellationToken ct)
    {
        string fullPath = Path.GetFullPath(path);
        if (!Directory.Exists(fullPath))
        {
            return new(null, "Target directory does not exist.");
        }

        return new(await this.SaveFolderAsync(fullPath, name, ct).ConfigureAwait(false));
    }

    private Task<FolderInfo> SaveFolderAsync(string path, string? name, CancellationToken ct)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(path);
        string fullPath = Path.GetFullPath(path);
        string displayName = string.IsNullOrWhiteSpace(name) ? Path.GetFileName(Path.TrimEndingDirectorySeparator(fullPath)) : name.Trim();
        return folders.UpsertFolderAsync(fullPath, string.IsNullOrWhiteSpace(displayName) ? fullPath : displayName, ct);
    }

    /// <inheritdoc cref="IFolderRepository.DeleteFolderAsync" />
    public Task<bool> DeleteFolderAsync(Guid id, CancellationToken ct) => folders.DeleteFolderAsync(id, ct);

    /// <summary>列出目录顶层文件。</summary>
    /// <param name="id">目录标识。</param>
    /// <param name="ct">取消令牌。</param>
    /// <returns>最多 200 个按名称排序的文件；目录不存在时为 null。</returns>
    public async Task<IReadOnlyList<string>?> ListFilesAsync(Guid id, CancellationToken ct)
    {
        FolderInfo? folder = await folders.GetFolderAsync(id, ct).ConfigureAwait(false);
        if (folder is null || !Directory.Exists(folder.Path))
        {
            return null;
        }

        return Directory.EnumerateFiles(folder.Path, "*", SearchOption.TopDirectoryOnly)
            .Select(static f => Path.GetFileName(f))
            .OrderBy(static name => name, StringComparer.OrdinalIgnoreCase)
            .Take(200)
            .ToList();
    }

    /// <summary>释放身份更新的同步资源。</summary>
    public void Dispose() => this._profileUpdateLock.Dispose();
}
