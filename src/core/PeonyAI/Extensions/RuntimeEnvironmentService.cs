// Copyright (c) ShuaiHua Du. All rights reserved.

using System.Diagnostics;
using System.Text;
using System.Text.Json;
using PeonyAI.Abstractions.Processes;
using PeonyAI.Storage;

namespace PeonyAI.Extensions;

/// <summary>
/// 表示本机单个开发/运行环境工具的探测与配置状态。
/// </summary>
/// <param name="Id">环境标识（如 <c>node</c>、<c>npm</c>、<c>python</c>、<c>dotnet</c>、<c>java</c>、<c>git</c>）。</param>
/// <param name="Name">显示名称。</param>
/// <param name="Description">在 Peony AI 中的用途说明。</param>
/// <param name="IsAvailable">是否可用。</param>
/// <param name="Version">探测到的版本号。</param>
/// <param name="ResolvedPath">当前生效的可执行文件路径。</param>
/// <param name="CustomPath">用户手动配置的自定义可执行文件路径。</param>
/// <param name="CanInstall">当前系统是否支持一键安装。</param>
/// <param name="InstallHint">建议的安装命令或提示。</param>
/// <param name="DownloadUrl">官方下载页地址。</param>
public sealed record RuntimeEnvironmentStatus(
    string Id,
    string Name,
    string Description,
    bool IsAvailable,
    string? Version,
    string? ResolvedPath,
    string? CustomPath,
    bool CanInstall,
    string? InstallHint,
    string DownloadUrl);

/// <summary>
/// 表示执行本机运行环境一键安装后的结果。
/// </summary>
/// <param name="Success">是否安装成功。</param>
/// <param name="Id">目标环境标识。</param>
/// <param name="Message">面向用户的结果说明。</param>
/// <param name="Command">实际执行的安装命令摘要。</param>
/// <param name="Output">安装命令输出尾部摘要。</param>
public sealed record RuntimeInstallResult(
    bool Success,
    string Id,
    string Message,
    string? Command = null,
    string? Output = null);

/// <summary>
/// 负责检测、持久化自定义路径并按操作系统包管理器一键安装常用本机运行环境（Node.js、npm、Python、.NET、Java、Git）。
/// </summary>
/// <param name="store">本地 SQLite 存储。</param>
public sealed class RuntimeEnvironmentService(PeonySqliteStore store)
{
    private const string SettingsKey = "runtime_environments";
    private static readonly TimeSpan probeTimeout = TimeSpan.FromSeconds(5);
    private static readonly TimeSpan installTimeout = TimeSpan.FromMinutes(5);
    private static readonly JsonSerializerOptions jsonOptions = new(JsonSerializerDefaults.Web);

    private static readonly RuntimeSpec[] runtimeSpecs =
    [
        new(
            "node",
            "Node.js",
            "运行本地 MCP 服务、前端构建及各类 CLI 智能体的基础运行时",
            ["node"],
            "--version",
            "https://nodejs.org/",
            BrewFormula: "node",
            WingetId: "OpenJS.NodeJS.LTS",
            AptPackage: "nodejs"),
        new(
            "npm",
            "npm",
            "用于一键安装或更新 Codex、Claude Code、GitHub Copilot、Pi Agent 与 Node MCP",
            ["npm"],
            "--version",
            "https://nodejs.org/",
            BrewFormula: "node",
            WingetId: "OpenJS.NodeJS.LTS",
            AptPackage: "npm"),
        new(
            "python",
            "Python",
            "运行 Python 脚本技能、数据分析工具及基于 Python 的本地 MCP 服务",
            OperatingSystem.IsWindows() ? ["python", "python3"] : ["python3", "python"],
            "--version",
            "https://www.python.org/downloads/",
            BrewFormula: "python",
            WingetId: "Python.Python.3.12",
            AptPackage: "python3"),
        new(
            "dotnet",
            ".NET SDK",
            "编译和运行 .NET 项目、测试与本地开发工具链",
            ["dotnet"],
            "--version",
            "https://dotnet.microsoft.com/download",
            BrewFormula: "dotnet-sdk",
            WingetId: "Microsoft.DotNet.SDK.10",
            AptPackage: "dotnet-sdk-8.0",
            BrewIsCask: true),
        new(
            "java",
            "Java (JDK)",
            "运行 Java / JVM 项目构建、分析工具及基于 JVM 的服务",
            ["java"],
            "-version",
            "https://adoptium.net/",
            BrewFormula: "openjdk",
            WingetId: "EclipseAdoptium.Temurin.21.JDK",
            AptPackage: "default-jdk"),
        new(
            "git",
            "Git",
            "代码仓库状态查询、差异比对及外部智能体协作所需版本控制工具",
            ["git"],
            "--version",
            "https://git-scm.com/downloads",
            BrewFormula: "git",
            WingetId: "Git.Git",
            AptPackage: "git"),
    ];

    /// <summary>
    /// 并行探测所有内置支持的本机运行环境状态。
    /// </summary>
    /// <param name="cancellationToken">取消令牌。</param>
    /// <returns>按固定顺序返回的环境状态列表。</returns>
    public async Task<IReadOnlyList<RuntimeEnvironmentStatus>> DetectAllAsync(CancellationToken cancellationToken = default)
    {
        Dictionary<string, string> customPaths = await this.LoadCustomPathsAsync(cancellationToken).ConfigureAwait(false);
        Task<RuntimeEnvironmentStatus>[] tasks =
        [
            .. runtimeSpecs.Select(spec =>
            {
                customPaths.TryGetValue(spec.Id, out string? customPath);
                return DetectSingleAsync(spec, customPath, cancellationToken);
            }),
        ];

        return await Task.WhenAll(tasks).ConfigureAwait(false);
    }

    /// <summary>
    /// 为指定运行环境保存或清除自定义可执行文件路径，并返回重新探测后的状态。
    /// </summary>
    /// <param name="id">环境标识。</param>
    /// <param name="customPath">自定义可执行文件路径（或所在目录）；为空时清除覆盖并恢复自动探测。</param>
    /// <param name="cancellationToken">取消令牌。</param>
    /// <returns>更新后的环境状态；未知标识返回 <see langword="null"/>。</returns>
    public async Task<RuntimeEnvironmentStatus?> SetCustomPathAsync(
        string id,
        string? customPath,
        CancellationToken cancellationToken = default)
    {
        RuntimeSpec? spec = FindSpec(id);
        if (spec is null)
        {
            return null;
        }

        Dictionary<string, string> customPaths = await this.LoadCustomPathsAsync(cancellationToken).ConfigureAwait(false);
        string? normalized = string.IsNullOrWhiteSpace(customPath) ? null : customPath.Trim();

        if (normalized is null)
        {
            customPaths.Remove(spec.Id);
        }
        else
        {
            customPaths[spec.Id] = normalized;
        }

        string json = JsonSerializer.Serialize(customPaths, jsonOptions);
        await store.SetSettingAsync(SettingsKey, json, cancellationToken).ConfigureAwait(false);
        return await DetectSingleAsync(spec, normalized, cancellationToken).ConfigureAwait(false);
    }

    /// <summary>
    /// 解析指定运行环境当前应使用的可执行文件路径（优先使用用户自定义路径，其次回退系统 PATH 探测）。
    /// </summary>
    /// <param name="id">环境标识。</param>
    /// <param name="cancellationToken">取消令牌。</param>
    /// <returns>可执行文件路径或默认命令名。</returns>
    public async Task<string> ResolveExecutableAsync(string id, CancellationToken cancellationToken = default)
    {
        RuntimeSpec? spec = FindSpec(id);
        if (spec is null)
        {
            return ExternalCliProcessRunner.ResolveExecutable(id);
        }

        Dictionary<string, string> customPaths = await this.LoadCustomPathsAsync(cancellationToken).ConfigureAwait(false);
        customPaths.TryGetValue(spec.Id, out string? customPath);
        return ResolveCandidateExecutable(spec, customPath);
    }

    /// <summary>
    /// 通过当前操作系统包管理器一键安装指定运行环境。
    /// </summary>
    /// <param name="id">环境标识。</param>
    /// <param name="cancellationToken">取消令牌。</param>
    /// <returns>安装结果。</returns>
    public async Task<RuntimeInstallResult> InstallAsync(string id, CancellationToken cancellationToken = default)
    {
        RuntimeSpec? spec = FindSpec(id);
        if (spec is null)
        {
            return new RuntimeInstallResult(false, id, $"不支持的环境标识 '{id}'。");
        }

        InstallPlan? plan = ResolveInstallPlan(spec);
        if (plan is null)
        {
            return new RuntimeInstallResult(
                false,
                spec.Id,
                $"当前系统未检测到可用的包管理器，请访问官方页面手动安装 {spec.Name}：{spec.DownloadUrl}");
        }

        ProcessStartInfo startInfo = new()
        {
            FileName = plan.Executable,
            RedirectStandardOutput = true,
            RedirectStandardError = true,
            UseShellExecute = false,
            CreateNoWindow = true,
            StandardOutputEncoding = Encoding.UTF8,
            StandardErrorEncoding = Encoding.UTF8,
        };
        foreach (string arg in plan.Arguments)
        {
            startInfo.ArgumentList.Add(arg);
        }

        using CancellationTokenSource timeoutCts = CancellationTokenSource.CreateLinkedTokenSource(cancellationToken);
        timeoutCts.CancelAfter(installTimeout);

        try
        {
            using Process? process = Process.Start(startInfo);
            if (process is null)
            {
                return new RuntimeInstallResult(false, spec.Id, $"未能启动安装命令：{plan.DisplayCommand}", plan.DisplayCommand);
            }

            await using CancellationTokenRegistration cancelReg = timeoutCts.Token.Register(() =>
                ExternalCliProcessRunner.TryKillProcessTree(process));

            Task<string> stdoutTask = process.StandardOutput.ReadToEndAsync(timeoutCts.Token);
            Task<string> stderrTask = process.StandardError.ReadToEndAsync(timeoutCts.Token);
            await process.WaitForExitAsync(timeoutCts.Token).ConfigureAwait(false);
            string stdout = await stdoutTask.ConfigureAwait(false);
            string stderr = await stderrTask.ConfigureAwait(false);

            string combined = string.Join(
                Environment.NewLine,
                new[] { stdout.Trim(), stderr.Trim() }.Where(static s => !string.IsNullOrWhiteSpace(s)));
            string tail = combined.Length > 600 ? combined[^600..] : combined;

            if (process.ExitCode == 0)
            {
                return new RuntimeInstallResult(true, spec.Id, $"已完成 {spec.Name} 安装。", plan.DisplayCommand, tail);
            }

            string reason = string.IsNullOrWhiteSpace(tail)
                ? $"安装命令退出码为 {process.ExitCode}。"
                : tail;
            return new RuntimeInstallResult(false, spec.Id, $"安装 {spec.Name} 失败：{reason}", plan.DisplayCommand, tail);
        }
        catch (OperationCanceledException) when (!cancellationToken.IsCancellationRequested)
        {
            return new RuntimeInstallResult(false, spec.Id, $"安装 {spec.Name} 超时（超过 5 分钟），请检查网络或手动运行：{plan.DisplayCommand}", plan.DisplayCommand);
        }
        catch (Exception ex)
        {
            return new RuntimeInstallResult(false, spec.Id, $"安装 {spec.Name} 出错：{ex.Message}", plan.DisplayCommand);
        }
    }

    private async Task<Dictionary<string, string>> LoadCustomPathsAsync(CancellationToken cancellationToken)
    {
        string? raw = await store.GetSettingAsync(SettingsKey, cancellationToken).ConfigureAwait(false);
        if (string.IsNullOrWhiteSpace(raw))
        {
            return new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase);
        }

        try
        {
            Dictionary<string, string>? parsed = JsonSerializer.Deserialize<Dictionary<string, string>>(raw, jsonOptions);
            return parsed is null
                ? new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase)
                : new Dictionary<string, string>(parsed, StringComparer.OrdinalIgnoreCase);
        }
        catch (JsonException)
        {
            return new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase);
        }
    }

    private static async Task<RuntimeEnvironmentStatus> DetectSingleAsync(
        RuntimeSpec spec,
        string? customPath,
        CancellationToken cancellationToken)
    {
        string executable = ResolveCandidateExecutable(spec, customPath);
        InstallPlan? plan = ResolveInstallPlan(spec);

        bool available = false;
        string? version = null;

        try
        {
            ProcessStartInfo startInfo = new()
            {
                FileName = executable,
                Arguments = spec.VersionArguments,
                RedirectStandardOutput = true,
                RedirectStandardError = true,
                UseShellExecute = false,
                CreateNoWindow = true,
                StandardOutputEncoding = Encoding.UTF8,
                StandardErrorEncoding = Encoding.UTF8,
            };

            using CancellationTokenSource timeoutCts = CancellationTokenSource.CreateLinkedTokenSource(cancellationToken);
            timeoutCts.CancelAfter(probeTimeout);

            using Process? process = Process.Start(startInfo);
            if (process is not null)
            {
                await using CancellationTokenRegistration cancelReg = timeoutCts.Token.Register(() =>
                    ExternalCliProcessRunner.TryKillProcessTree(process));

                Task<string> stdoutTask = process.StandardOutput.ReadToEndAsync(timeoutCts.Token);
                Task<string> stderrTask = process.StandardError.ReadToEndAsync(timeoutCts.Token);
                await process.WaitForExitAsync(timeoutCts.Token).ConfigureAwait(false);
                string stdout = await stdoutTask.ConfigureAwait(false);
                string stderr = await stderrTask.ConfigureAwait(false);

                if (process.ExitCode == 0)
                {
                    available = true;
                    string rawOutput = !string.IsNullOrWhiteSpace(stdout) ? stdout : stderr;
                    version = rawOutput
                        .Split(['\r', '\n'], StringSplitOptions.RemoveEmptyEntries)
                        .FirstOrDefault()?.Trim() ?? "installed";
                }
            }
        }
        catch (Exception)
        {
            available = false;
        }

        string? resolvedPath = available && Path.IsPathRooted(executable) ? executable : null;
        return new RuntimeEnvironmentStatus(
            spec.Id,
            spec.Name,
            spec.Description,
            available,
            version,
            resolvedPath,
            customPath,
            plan is not null,
            plan?.DisplayCommand ?? $"下载安装：{spec.DownloadUrl}",
            spec.DownloadUrl);
    }

    private static string ResolveCandidateExecutable(RuntimeSpec spec, string? customPath)
    {
        if (!string.IsNullOrWhiteSpace(customPath))
        {
            string trimmed = customPath.Trim();
            if (Directory.Exists(trimmed))
            {
                string[] extensions = OperatingSystem.IsWindows() ? [".exe", ".cmd", ".bat", ""] : [""];
                foreach (string cmd in spec.CommandNames)
                {
                    foreach (string ext in extensions)
                    {
                        string candidate = Path.Combine(trimmed, cmd + ext);
                        if (File.Exists(candidate))
                        {
                            return candidate;
                        }
                    }
                }
            }

            return trimmed;
        }

        foreach (string cmd in spec.CommandNames)
        {
            string resolved = ExternalCliProcessRunner.ResolveExecutable(cmd);
            if (Path.IsPathRooted(resolved) && File.Exists(resolved))
            {
                return resolved;
            }
        }

        return spec.CommandNames[0];
    }

    private static InstallPlan? ResolveInstallPlan(RuntimeSpec spec)
    {
        if (OperatingSystem.IsMacOS() && !string.IsNullOrWhiteSpace(spec.BrewFormula))
        {
            string brew = ExternalCliProcessRunner.ResolveExecutable("brew");
            if (Path.IsPathRooted(brew) && File.Exists(brew))
            {
                string[] args = spec.BrewIsCask
                    ? ["install", "--cask", spec.BrewFormula]
                    : ["install", spec.BrewFormula];
                string display = spec.BrewIsCask
                    ? $"brew install --cask {spec.BrewFormula}"
                    : $"brew install {spec.BrewFormula}";
                return new InstallPlan(brew, args, display);
            }
        }
        else if (OperatingSystem.IsWindows() && !string.IsNullOrWhiteSpace(spec.WingetId))
        {
            string winget = ExternalCliProcessRunner.ResolveExecutable("winget");
            if (Path.IsPathRooted(winget) && File.Exists(winget))
            {
                string[] args =
                [
                    "install",
                    "--id",
                    spec.WingetId,
                    "--exact",
                    "--silent",
                    "--accept-package-agreements",
                    "--accept-source-agreements",
                ];
                return new InstallPlan(winget, args, $"winget install --id {spec.WingetId} -e");
            }
        }
        else if (OperatingSystem.IsLinux() && !string.IsNullOrWhiteSpace(spec.AptPackage))
        {
            string brew = ExternalCliProcessRunner.ResolveExecutable("brew");
            if (Path.IsPathRooted(brew) && File.Exists(brew) && !string.IsNullOrWhiteSpace(spec.BrewFormula) && !spec.BrewIsCask)
            {
                return new InstallPlan(brew, ["install", spec.BrewFormula], $"brew install {spec.BrewFormula}");
            }
        }

        return null;
    }

    private static RuntimeSpec? FindSpec(string id)
    {
        return runtimeSpecs.FirstOrDefault(s => string.Equals(s.Id, id.Trim(), StringComparison.OrdinalIgnoreCase));
    }

    private sealed record RuntimeSpec(
        string Id,
        string Name,
        string Description,
        string[] CommandNames,
        string VersionArguments,
        string DownloadUrl,
        string? BrewFormula,
        string? WingetId,
        string? AptPackage,
        bool BrewIsCask = false);

    private sealed record InstallPlan(string Executable, string[] Arguments, string DisplayCommand);
}
