// Copyright (c) ShuaiHua Du. All rights reserved.

namespace PeonyAI.Abstractions.Tools;

/// <summary>
/// 提供工作区文件夹边界校验（含符号链接防逃逸）、文件写删前自动备份及一键回滚的统一抽象。
/// </summary>
public interface IWorkspaceFileGuard
{
    /// <summary>
    /// 校验并解析目标路径，确保其（以及已存在的符号链接真实目标）严格落在绑定文件夹根目录内。
    /// </summary>
    /// <param name="folderRoot">绑定文件夹绝对路径。</param>
    /// <param name="relativeOrAbsolutePath">相对路径或位于根目录内的绝对路径。</param>
    /// <returns>规范化后的安全绝对路径。</returns>
    string ResolveSafePath(string folderRoot, string relativeOrAbsolutePath);

    /// <summary>
    /// 在文件夹边界内安全写入文本文件，并在覆盖已有文件前自动留存备份快照。
    /// </summary>
    /// <param name="taskId">所属任务标识。</param>
    /// <param name="folderRoot">绑定文件夹绝对路径。</param>
    /// <param name="relativePath">相对路径或位于根目录内的绝对路径。</param>
    /// <param name="content">要写入的文本内容。</param>
    /// <param name="cancellationToken">取消令牌。</param>
    /// <returns>持久化的文件变更记录。</returns>
    Task<FileChangeRecord> WriteTextFileAsync(
        Guid taskId,
        string folderRoot,
        string relativePath,
        string content,
        CancellationToken cancellationToken = default);

    /// <summary>
    /// 在文件夹边界内安全删除文件，并在删除前自动留存备份快照。
    /// </summary>
    /// <param name="taskId">所属任务标识。</param>
    /// <param name="folderRoot">绑定文件夹绝对路径。</param>
    /// <param name="relativePath">相对路径或位于根目录内的绝对路径。</param>
    /// <param name="cancellationToken">取消令牌。</param>
    /// <returns>持久化的文件变更记录。</returns>
    Task<FileChangeRecord> DeleteFileAsync(
        Guid taskId,
        string folderRoot,
        string relativePath,
        CancellationToken cancellationToken = default);

    /// <summary>
    /// 恢复指定任务的全部未恢复文件改动，或仅恢复单条指定改动。
    /// </summary>
    /// <param name="taskId">任务标识。</param>
    /// <param name="folderRoot">绑定文件夹绝对路径。</param>
    /// <param name="changeId">可选单条变更标识；为 <see langword="null"/> 时按逆序恢复全部。</param>
    /// <param name="cancellationToken">取消令牌。</param>
    /// <returns>本次成功恢复的记录条数。</returns>
    Task<int> RestoreAsync(
        Guid taskId,
        string folderRoot,
        Guid? changeId = null,
        CancellationToken cancellationToken = default);
}
