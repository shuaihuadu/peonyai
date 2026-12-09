// Copyright (c) ShuaiHua Du. All rights reserved.

namespace PeonyAI.Abstractions.Processes;

/// <summary>
/// 默认的跨平台可执行文件定位器，支持首选路径覆盖与常见用户目录回退扫描。
/// </summary>
public sealed class DefaultExecutableLocator : IExecutableLocator
{
    private readonly ConcurrentDictionary<string, string> _preferredExecutables = new(StringComparer.OrdinalIgnoreCase);

    /// <summary>
    /// 获取共享的默认定位器实例（供尚未注入容器的兼容静态入口使用）。
    /// </summary>
    public static DefaultExecutableLocator Shared { get; } = new();

    /// <inheritdoc />
    public void RegisterPreferred(string commandName, string executablePath)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(commandName);
        ArgumentException.ThrowIfNullOrWhiteSpace(executablePath);
        this._preferredExecutables[commandName.Trim()] = executablePath.Trim();
    }

    /// <inheritdoc />
    public void ClearPreferred(string commandName)
    {
        if (!string.IsNullOrWhiteSpace(commandName))
        {
            this._preferredExecutables.TryRemove(commandName.Trim(), out _);
        }
    }

    /// <inheritdoc />
    public string Resolve(string commandName)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(commandName);
        if (Path.IsPathRooted(commandName) && File.Exists(commandName))
        {
            return commandName;
        }

        if (this._preferredExecutables.TryGetValue(commandName.Trim(), out string? preferredPath)
            && Path.IsPathRooted(preferredPath)
            && File.Exists(preferredPath))
        {
            return preferredPath;
        }

        List<string> searchDirs = [];
        string? envPath = Environment.GetEnvironmentVariable("PATH");
        if (!string.IsNullOrWhiteSpace(envPath))
        {
            searchDirs.AddRange(envPath.Split(Path.PathSeparator, StringSplitOptions.RemoveEmptyEntries));
        }

        string userHome = Environment.GetFolderPath(Environment.SpecialFolder.UserProfile);
        if (!OperatingSystem.IsWindows())
        {
            searchDirs.Add("/opt/homebrew/bin");
            searchDirs.Add("/usr/local/bin");
            if (!string.IsNullOrWhiteSpace(userHome))
            {
                searchDirs.Add(Path.Combine(userHome, ".local", "bin"));
                searchDirs.Add(Path.Combine(userHome, ".npm-global", "bin"));
                searchDirs.Add(Path.Combine(userHome, ".cargo", "bin"));
            }
        }
        else if (!string.IsNullOrWhiteSpace(userHome))
        {
            searchDirs.Add(Path.Combine(userHome, "AppData", "Roaming", "npm"));
            searchDirs.Add(Path.Combine(userHome, ".local", "bin"));
        }

        string[] extensions = OperatingSystem.IsWindows()
            ? [".exe", ".cmd", ".bat", ""]
            : [""];

        foreach (string dir in searchDirs.Distinct(StringComparer.OrdinalIgnoreCase))
        {
            if (string.IsNullOrWhiteSpace(dir))
            {
                continue;
            }

            foreach (string ext in extensions)
            {
                string candidate = Path.Combine(dir.Trim(), commandName + ext);
                if (File.Exists(candidate))
                {
                    return candidate;
                }
            }
        }

        return commandName;
    }
}
