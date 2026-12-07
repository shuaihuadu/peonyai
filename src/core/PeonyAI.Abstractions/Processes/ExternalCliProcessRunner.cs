// Copyright (c) ShuaiHua Du. All rights reserved.

using System.Collections.Concurrent;
using System.Diagnostics;
using System.Runtime.CompilerServices;
using System.Text;
using PeonyAI.Abstractions.Agents;

namespace PeonyAI.Abstractions.Processes;

/// <summary>
/// 为外部 Agent 运行时与本地 MCP 子进程提供跨平台可执行文件探测、Stdio 流式读取与进程树回收基座。
/// </summary>
public static class ExternalCliProcessRunner
{
    private static readonly ConcurrentDictionary<string, string> preferredExecutables = new(StringComparer.OrdinalIgnoreCase);

    /// <summary>
    /// 注册指定命令的首选绝对路径（例如通过内置安装器刚安装的最新版 CLI），避免被系统 PATH 中靠前的旧版本遮蔽。
    /// </summary>
    /// <param name="commandName">命令名称（如 claude / codex / copilot / pi / agy）。</param>
    /// <param name="executablePath">可执行文件的绝对路径。</param>
    public static void RegisterPreferredExecutable(string commandName, string executablePath)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(commandName);
        ArgumentException.ThrowIfNullOrWhiteSpace(executablePath);
        preferredExecutables[commandName.Trim()] = executablePath.Trim();
    }

    /// <summary>
    /// 清除指定命令的首选路径覆盖。
    /// </summary>
    /// <param name="commandName">命令名称。</param>
    public static void ClearPreferredExecutable(string commandName)
    {
        if (!string.IsNullOrWhiteSpace(commandName))
        {
            preferredExecutables.TryRemove(commandName.Trim(), out _);
        }
    }

    /// <summary>
    /// 在系统 PATH 与常见用户安装目录中解析可执行文件路径。
    /// </summary>
    /// <param name="commandName">命令名称（如 codex / claude / copilot / pi）。</param>
    /// <returns>找到的绝对路径；未找到时返回原始命令名。</returns>
    public static string ResolveExecutable(string commandName)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(commandName);
        if (Path.IsPathRooted(commandName) && File.Exists(commandName))
        {
            return commandName;
        }

        if (preferredExecutables.TryGetValue(commandName.Trim(), out string? preferredPath)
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

    /// <summary>
    /// 探测本机 CLI 是否可用并返回版本号。
    /// </summary>
    /// <param name="commandName">命令名称。</param>
    /// <param name="versionArguments">版本查询参数（如 --version）。</param>
    /// <param name="missingMessage">未安装时的提示文案。</param>
    /// <param name="cancellationToken">取消令牌。</param>
    /// <returns>探测结果。</returns>
    public static async Task<AgentAvailability> ProbeAsync(
        string commandName,
        string versionArguments,
        string missingMessage,
        CancellationToken cancellationToken = default)
    {
        try
        {
            string executable = ResolveExecutable(commandName);
            ProcessStartInfo startInfo = new()
            {
                FileName = executable,
                Arguments = versionArguments,
                RedirectStandardOutput = true,
                RedirectStandardError = true,
                UseShellExecute = false,
                CreateNoWindow = true,
            };

            using Process? process = Process.Start(startInfo);
            if (process is null)
            {
                return new AgentAvailability(false, null, missingMessage);
            }

            Task<string> stdoutTask = process.StandardOutput.ReadToEndAsync(cancellationToken);
            Task<string> stderrTask = process.StandardError.ReadToEndAsync(cancellationToken);
            await process.WaitForExitAsync(cancellationToken).ConfigureAwait(false);
            string stdout = await stdoutTask.ConfigureAwait(false);
            _ = await stderrTask.ConfigureAwait(false);

            if (process.ExitCode != 0)
            {
                return new AgentAvailability(false, null, missingMessage);
            }

            string version = stdout.Split(['\r', '\n'], StringSplitOptions.RemoveEmptyEntries).FirstOrDefault()?.Trim() ?? "installed";
            return new AgentAvailability(true, version, "Ready");
        }
        catch (Exception)
        {
            return new AgentAvailability(false, null, missingMessage);
        }
    }

    /// <summary>
    /// 启动外部 CLI 子进程并按行流式读取标准输出，同时异步收集标准错误并在取消时回收整个进程树。
    /// </summary>
    /// <param name="commandName">命令名称。</param>
    /// <param name="arguments">参数列表。</param>
    /// <param name="workingDirectory">工作目录。</param>
    /// <param name="stderrBuffer">用于收集标准错误日志的缓冲区。</param>
    /// <param name="cancellationToken">取消令牌。</param>
    /// <returns>标准输出逐行异步流。</returns>
    public static IAsyncEnumerable<string> StreamLinesAsync(
        string commandName,
        IReadOnlyList<string> arguments,
        string workingDirectory,
        StringBuilder stderrBuffer,
        CancellationToken cancellationToken = default)
    {
        return StreamLinesAsync(commandName, arguments, workingDirectory, stderrBuffer, environmentVariables: null, cancellationToken);
    }

    /// <summary>
    /// 启动外部 CLI 子进程并注入可选环境变量，按行流式读取标准输出并在取消时回收整个进程树。
    /// </summary>
    /// <param name="commandName">命令名称。</param>
    /// <param name="arguments">参数列表。</param>
    /// <param name="workingDirectory">工作目录。</param>
    /// <param name="stderrBuffer">用于收集标准错误日志的缓冲区。</param>
    /// <param name="environmentVariables">可选的子进程环境变量覆盖项。</param>
    /// <param name="cancellationToken">取消令牌。</param>
    /// <returns>标准输出逐行异步流。</returns>
    public static async IAsyncEnumerable<string> StreamLinesAsync(
        string commandName,
        IReadOnlyList<string> arguments,
        string workingDirectory,
        StringBuilder stderrBuffer,
        IReadOnlyDictionary<string, string>? environmentVariables,
        [EnumeratorCancellation] CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(arguments);
        ArgumentNullException.ThrowIfNull(stderrBuffer);

        string executable = ResolveExecutable(commandName);
        ProcessStartInfo startInfo = new()
        {
            FileName = executable,
            WorkingDirectory = workingDirectory,
            RedirectStandardOutput = true,
            RedirectStandardError = true,
            RedirectStandardInput = false,
            UseShellExecute = false,
            CreateNoWindow = true,
            StandardOutputEncoding = Encoding.UTF8,
            StandardErrorEncoding = Encoding.UTF8,
        };

        if (environmentVariables is not null)
        {
            foreach (KeyValuePair<string, string> pair in environmentVariables)
            {
                if (!string.IsNullOrWhiteSpace(pair.Key))
                {
                    startInfo.Environment[pair.Key] = pair.Value;
                }
            }
        }

        foreach (string arg in arguments)
        {
            startInfo.ArgumentList.Add(arg);
        }

        using Process process = Process.Start(startInfo)
            ?? throw new InvalidOperationException($"Failed to start external process '{commandName}'.");

        await using CancellationTokenRegistration cancelRegistration = cancellationToken.Register(() => TryKillProcessTree(process));

        Task stderrTask = Task.Run(
            async () =>
            {
                try
                {
                    string err = await process.StandardError.ReadToEndAsync(CancellationToken.None).ConfigureAwait(false);
                    if (!string.IsNullOrWhiteSpace(err))
                    {
                        lock (stderrBuffer)
                        {
                            stderrBuffer.Append(err);
                        }
                    }
                }
                catch (Exception)
                {
                    // Ignore stderr drain failures during process teardown.
                }
            },
            CancellationToken.None);

        try
        {
            string? line;
            while ((line = await process.StandardOutput.ReadLineAsync(cancellationToken).ConfigureAwait(false)) is not null)
            {
                yield return line;
            }

            await process.WaitForExitAsync(cancellationToken).ConfigureAwait(false);
        }
        finally
        {
            if (!process.HasExited)
            {
                TryKillProcessTree(process);
            }

            await stderrTask.ConfigureAwait(false);
        }
    }

    /// <summary>
    /// 安全终止子进程及其派生进程树。
    /// </summary>
    /// <param name="process">目标进程。</param>
    public static void TryKillProcessTree(Process process)
    {
        ArgumentNullException.ThrowIfNull(process);
        try
        {
            if (!process.HasExited)
            {
                process.Kill(entireProcessTree: true);
            }
        }
        catch (Exception)
        {
            // Process may have already exited.
        }
    }
}
