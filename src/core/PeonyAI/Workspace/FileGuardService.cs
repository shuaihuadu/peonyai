// Copyright (c) ShuaiHua Du. All rights reserved.

namespace PeonyAI;

/// <summary>
/// 提供文件夹路径越界保护、文件修改前自动备份以及单文件/整任务一键恢复原样能力。
/// </summary>
/// <param name="store">文件变更记录仓储。</param>
/// <param name="checkpointsRoot">备份快照根目录。</param>
/// <param name="events">任务事件存储；为空时仅保存传统文件变更记录。</param>
public sealed class FileGuardService(IFileChangeRepository store, string checkpointsRoot, ITaskEventStore? events = null) : IWorkspaceFileGuard
{
    /// <summary>
    /// 校验并解析目标相对路径，确保其严格落在绑定的文件夹根目录内，防止路径穿越与符号链接逃逸。
    /// </summary>
    /// <param name="folderRoot">绑定文件夹绝对路径。</param>
    /// <param name="relativePath">目标相对路径。</param>
    /// <returns>规范化后的安全绝对路径。</returns>
    public static string ResolveSafePath(string folderRoot, string relativePath)
    {
        return WorkspacePathGuard.ResolveSafePath(folderRoot, relativePath);
    }

    /// <inheritdoc />
    string IWorkspaceFileGuard.ResolveSafePath(string folderRoot, string relativeOrAbsolutePath)
    {
        return WorkspacePathGuard.ResolveSafePath(folderRoot, relativeOrAbsolutePath);
    }

    /// <summary>
    /// 在文件夹边界内安全写入文本文件，并在覆盖已有文件前自动留存备份快照。
    /// </summary>
    /// <param name="taskId">所属任务标识。</param>
    /// <param name="folderRoot">绑定文件夹绝对路径。</param>
    /// <param name="relativePath">相对路径。</param>
    /// <param name="content">要写入的文本内容。</param>
    /// <param name="cancellationToken">取消令牌。</param>
    /// <returns>持久化的文件变更记录。</returns>
    public async Task<FileChangeRecord> WriteTextFileAsync(
        Guid taskId,
        string folderRoot,
        string relativePath,
        string content,
        CancellationToken cancellationToken = default)
    {
        string targetPath = ResolveSafePath(folderRoot, relativePath);
        string? parentDir = Path.GetDirectoryName(targetPath);
        if (!string.IsNullOrEmpty(parentDir))
        {
            Directory.CreateDirectory(parentDir);
        }

        bool existed = File.Exists(targetPath);
        string? backupPath = null;
        if (existed)
        {
            backupPath = await this.BackupFileAsync(taskId, targetPath, cancellationToken).ConfigureAwait(false);
        }

        await File.WriteAllTextAsync(targetPath, content, new UTF8Encoding(encoderShouldEmitUTF8Identifier: false), cancellationToken).ConfigureAwait(false);

        FileChangeRecord record = new(
            Guid.CreateVersion7(),
            taskId,
            relativePath.Replace('\\', '/'),
            existed ? FileChangeType.Modified : FileChangeType.Added,
            backupPath,
            existed ? "Modified file content" : "Created new file",
            false,
            DateTimeOffset.UtcNow);

        return await this.RecordChangeAsync(record, cancellationToken).ConfigureAwait(false);
    }

    /// <summary>
    /// 在文件夹边界内安全删除文件，并在删除前自动留存备份快照。
    /// </summary>
    /// <param name="taskId">所属任务标识。</param>
    /// <param name="folderRoot">绑定文件夹绝对路径。</param>
    /// <param name="relativePath">相对路径。</param>
    /// <param name="cancellationToken">取消令牌。</param>
    /// <returns>持久化的文件变更记录。</returns>
    public async Task<FileChangeRecord> DeleteFileAsync(
        Guid taskId,
        string folderRoot,
        string relativePath,
        CancellationToken cancellationToken = default)
    {
        string targetPath = ResolveSafePath(folderRoot, relativePath);
        if (!File.Exists(targetPath))
        {
            throw new FileNotFoundException($"File not found: {relativePath}", targetPath);
        }

        string backupPath = await this.BackupFileAsync(taskId, targetPath, cancellationToken).ConfigureAwait(false);
        File.Delete(targetPath);

        FileChangeRecord record = new(
            Guid.CreateVersion7(),
            taskId,
            relativePath.Replace('\\', '/'),
            FileChangeType.Deleted,
            backupPath,
            "Deleted file",
            false,
            DateTimeOffset.UtcNow);

        return await this.RecordChangeAsync(record, cancellationToken).ConfigureAwait(false);
    }

    private async Task<FileChangeRecord> RecordChangeAsync(FileChangeRecord change, CancellationToken cancellationToken = default)
    {
        if (events is not null)
        {
            IReadOnlyList<TaskEventRecord> history = await events.ListTaskEventsAsync(change.TaskId, cancellationToken: cancellationToken).ConfigureAwait(false);
            TaskEventRecord? turn = history.LastOrDefault(static item => item.EventType == "UserMessageEvent");
            if (turn is not null && TaskService.ReadRunFolderId(turn) is Guid folderId)
            {
                string payload = JsonSerializer.Serialize(new { changeId = change.Id, folderId }, JsonDefaults.Web);
                await events.AppendTaskEventAsync(change.TaskId, TaskService.FileChangeWorkspace, payload, cancellationToken).ConfigureAwait(false);
            }
        }

        return await store.RecordFileChangeAsync(change, cancellationToken).ConfigureAwait(false);
    }

    /// <summary>
    /// 恢复指定任务的全部未恢复文件改动，或仅恢复单条指定改动。
    /// </summary>
    /// <param name="taskId">任务标识。</param>
    /// <param name="folderRoot">绑定文件夹绝对路径。</param>
    /// <param name="changeId">可选单条变更标识；为 <see langword="null"/> 时按逆序恢复全部。</param>
    /// <param name="cancellationToken">取消令牌。</param>
    /// <returns>本次成功恢复的记录条数。</returns>
    public async Task<int> RestoreAsync(
        Guid taskId,
        string folderRoot,
        Guid? changeId = null,
        CancellationToken cancellationToken = default)
    {
        IReadOnlyList<FileChangeRecord> allChanges = await store.ListFileChangesAsync(taskId, cancellationToken).ConfigureAwait(false);
        IEnumerable<FileChangeRecord> targets = allChanges
            .Where(c => !c.Restored && (changeId is null || c.Id == changeId.Value))
            .Reverse();

        int restoredCount = 0;
        foreach (FileChangeRecord change in targets)
        {
            string targetPath = ResolveSafePath(folderRoot, change.RelativePath);
            if (change.ChangeType == FileChangeType.Added)
            {
                if (File.Exists(targetPath))
                {
                    File.Delete(targetPath);
                }
            }
            else if (!string.IsNullOrWhiteSpace(change.BackupBlobPath) && File.Exists(change.BackupBlobPath))
            {
                string? parentDir = Path.GetDirectoryName(targetPath);
                if (!string.IsNullOrEmpty(parentDir))
                {
                    Directory.CreateDirectory(parentDir);
                }

                File.Copy(change.BackupBlobPath, targetPath, overwrite: true);
            }

            await store.MarkFileChangeRestoredAsync(change.Id, cancellationToken).ConfigureAwait(false);
            restoredCount++;
        }

        return restoredCount;
    }

    private async Task<string> BackupFileAsync(Guid taskId, string sourceFilePath, CancellationToken cancellationToken)
    {
        byte[] bytes = await File.ReadAllBytesAsync(sourceFilePath, cancellationToken).ConfigureAwait(false);
        string hash = Convert.ToHexString(SHA256.HashData(bytes));
        string taskBackupDir = Path.Combine(checkpointsRoot, taskId.ToString("D"));
        Directory.CreateDirectory(taskBackupDir);
        string backupPath = Path.Combine(taskBackupDir, $"{hash}.bak");
        if (!File.Exists(backupPath))
        {
            await File.WriteAllBytesAsync(backupPath, bytes, cancellationToken).ConfigureAwait(false);
        }

        return backupPath;
    }
}
