// Copyright (c) ShuaiHua Du. All rights reserved.

namespace PeonyAI.Abstractions.Tools;

/// <summary>
/// 提供跨平台工作区路径规范化与符号链接防逃逸校验工具。
/// </summary>
public static class WorkspacePathGuard
{
    /// <summary>
    /// 校验并解析目标路径，确保规范化路径及其已存在的父目录/目标文件的符号链接真实指向都严格落在绑定文件夹内。
    /// </summary>
    /// <param name="folderRoot">绑定文件夹绝对路径。</param>
    /// <param name="relativeOrAbsolutePath">相对路径或位于绑定目录内的绝对路径。</param>
    /// <returns>规范化后的安全绝对路径。</returns>
    public static string ResolveSafePath(string folderRoot, string relativeOrAbsolutePath)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(folderRoot);
        ArgumentException.ThrowIfNullOrWhiteSpace(relativeOrAbsolutePath);

        string normalizedRoot = NormalizeRoot(folderRoot);
        string resolvedRoot = ResolveExistingRealPath(normalizedRoot);

        string combined = Path.IsPathRooted(relativeOrAbsolutePath)
            ? Path.GetFullPath(relativeOrAbsolutePath)
            : Path.GetFullPath(Path.Combine(normalizedRoot, relativeOrAbsolutePath));

        EnsureWithinRoot(combined, normalizedRoot, relativeOrAbsolutePath);

        // 检查目标路径及其最近的已存在祖先目录，防止通过工作区内的符号链接逃逸到外部文件系统。
        string? probe = combined;
        while (!string.IsNullOrEmpty(probe))
        {
            if (File.Exists(probe) || Directory.Exists(probe))
            {
                string realTarget = ResolveExistingRealPath(probe);
                EnsureWithinRoot(realTarget, resolvedRoot, relativeOrAbsolutePath);
                break;
            }

            string? parent = Path.GetDirectoryName(probe);
            if (string.Equals(parent, probe, StringComparison.Ordinal))
            {
                break;
            }

            probe = parent;
        }

        return combined;
    }

    /// <summary>
    /// 判断给定路径是否安全落在工作区文件夹边界内（含符号链接校验）。
    /// </summary>
    /// <param name="folderRoot">绑定文件夹绝对路径。</param>
    /// <param name="candidatePath">待校验路径。</param>
    /// <returns>合法返回 <see langword="true"/>，否则返回 <see langword="false"/>。</returns>
    public static bool IsInsideFolder(string folderRoot, string candidatePath)
    {
        try
        {
            _ = ResolveSafePath(folderRoot, candidatePath);
            return true;
        }
        catch (Exception)
        {
            return false;
        }
    }

    private static string NormalizeRoot(string path)
    {
        return Path.GetFullPath(path).TrimEnd(Path.DirectorySeparatorChar, Path.AltDirectorySeparatorChar);
    }

    private static string ResolveExistingRealPath(string fullPath)
    {
        try
        {
            FileSystemInfo? info = Directory.Exists(fullPath)
                ? new DirectoryInfo(fullPath)
                : File.Exists(fullPath)
                    ? new FileInfo(fullPath)
                    : null;

            FileSystemInfo? finalTarget = info?.ResolveLinkTarget(returnFinalTarget: true);
            if (finalTarget is not null)
            {
                return NormalizeRoot(finalTarget.FullName);
            }
        }
        catch (Exception)
        {
            // Fall back to lexical full path if symlink resolution is unsupported on the current filesystem.
        }

        return NormalizeRoot(fullPath);
    }

    private static void EnsureWithinRoot(string candidateFullPath, string rootFullPath, string originalInput)
    {
        StringComparison comparison = OperatingSystem.IsWindows()
            ? StringComparison.OrdinalIgnoreCase
            : StringComparison.Ordinal;

        string rootPrefix = rootFullPath + Path.DirectorySeparatorChar;
        if (!candidateFullPath.StartsWith(rootPrefix, comparison)
            && !string.Equals(candidateFullPath, rootFullPath, comparison))
        {
            throw new UnauthorizedAccessException($"Path '{originalInput}' escapes the bound folder boundary.");
        }
    }
}
