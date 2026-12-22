// Copyright (c) ShuaiHua Du. All rights reserved.

using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Logging.Abstractions;

namespace PeonyAI;

/// <summary>
/// 管理工作空间设置、用户身份和目录。
/// </summary>
/// <param name="profiles">用户身份仓储。</param>
/// <param name="folders">文件夹仓储。</param>
/// <param name="settings">应用设置存储。</param>
/// <param name="logger">记录身份和默认工作空间变更。</param>
public sealed class WorkspaceService(IProfileRepository profiles, IFolderRepository folders, IAppSettingsStore settings, ILogger<WorkspaceService> logger) : IDisposable
{
    private readonly SemaphoreSlim _profileUpdateLock = new(1, 1);

    /// <summary>
    /// 创建不输出运行日志的工作空间服务。
    /// </summary>
    /// <param name="profiles">用户身份仓储。</param>
    /// <param name="folders">文件夹仓储。</param>
    /// <param name="settings">应用设置存储。</param>
    public WorkspaceService(IProfileRepository profiles, IFolderRepository folders, IAppSettingsStore settings)
        : this(profiles, folders, settings, NullLogger<WorkspaceService>.Instance)
    {
    }

    /// <inheritdoc cref="IProfileRepository.ListProfilesAsync" />
    public Task<IReadOnlyList<UserProfile>> ListProfilesAsync(CancellationToken ct) => profiles.ListProfilesAsync(ct);

    /// <summary>
    /// 保存用户身份。
    /// </summary>
    /// <param name="id">身份标识。</param>
    /// <param name="profile">身份信息。</param>
    /// <param name="ct">取消令牌。</param>
    /// <returns>保存后的身份。</returns>
    /// <remarks>设为当前使用的身份时，会一并停用其他正在使用的身份；保存未启用的身份不影响其他身份。</remarks>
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
            logger.LogInformation("Profile {ProfileId} was saved; active: {IsActive}.", id, updated.IsActive);
            return saved[^1];
        }
        finally
        {
            this._profileUpdateLock.Release();
        }
    }

    /// <summary>
    /// 查找仍可用的默认工作空间目录。
    /// </summary>
    /// <param name="ct">取消令牌。</param>
    /// <returns>可用的默认目录；未设置、设置无法读取或目录已不可用时返回 <see langword="null"/>。</returns>
    /// <remarks>原目录记录不可用但设置中的路径仍存在时，会按路径重新登记目录。</remarks>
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
            JsonElement root = doc.RootElement;
            if (root.ValueKind != JsonValueKind.Object)
            {
                return null;
            }

            string? folderIdStr = root.TryGetProperty("folderId", out JsonElement idProp) && idProp.ValueKind == JsonValueKind.String
                ? idProp.GetString()
                : null;
            if (Guid.TryParse(folderIdStr, out Guid folderId))
            {
                FolderInfo? folder = await folders.GetFolderAsync(folderId, ct).ConfigureAwait(false);
                if (folder is not null && Directory.Exists(folder.Path))
                {
                    return folder;
                }
            }

            string? savedPath = root.TryGetProperty("path", out JsonElement pathProp) && pathProp.ValueKind == JsonValueKind.String
                ? pathProp.GetString()
                : null;
            if (!string.IsNullOrWhiteSpace(savedPath) && Directory.Exists(savedPath))
            {
                return await this.SaveFolderAsync(savedPath, null, ct).ConfigureAwait(false);
            }
        }
        catch (JsonException)
        {
            return null;
        }

        return null;
    }

    /// <summary>
    /// 保存或清除默认工作空间。
    /// </summary>
    /// <param name="path">现有目录的路径；为空或仅含空白时清除默认设置。</param>
    /// <param name="ct">取消令牌。</param>
    /// <returns>设置成功时返回目录，清除成功时不返回目录，目录不存在时返回失败原因。</returns>
    /// <remarks>先登记目录，再保存默认设置。保存设置失败时，已登记的目录不会撤销。</remarks>
    public async Task<OperationResult<FolderInfo>> SetDefaultWorkspaceAsync(string? path, CancellationToken ct)
    {
        if (string.IsNullOrWhiteSpace(path))
        {
            await settings.SetSettingAsync("default_workspace", "{}", ct).ConfigureAwait(false);
            logger.LogInformation("The default workspace was cleared.");
            return new(null);
        }

        string fullPath = Path.GetFullPath(path.Trim());
        if (!Directory.Exists(fullPath))
        {
            return new(null, PeonyErrors.DirectoryNotFound);
        }

        FolderInfo folder = await this.SaveFolderAsync(fullPath, null, ct).ConfigureAwait(false);
        string payload = JsonSerializer.Serialize(new { folderId = folder.Id.ToString("D"), path = folder.Path });
        await settings.SetSettingAsync("default_workspace", payload, ct).ConfigureAwait(false);
        logger.LogInformation("Folder {FolderId} was set as the default workspace.", folder.Id);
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
            return new(null, PeonyErrors.DirectoryNotFound);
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
