// Copyright (c) ShuaiHua Du. All rights reserved.

namespace PeonyAI.Extensions;

/// <summary>
/// 负责检测、持久化自定义路径并通过 <see cref="IPackageManagerStrategy"/> 按操作系统包管理器一键安装常用本机运行环境。
/// </summary>
/// <param name="store">工作空间持久化契约。</param>
/// <param name="processRunner">可选的外部进程运行器。</param>
/// <param name="packageManagers">可选的操作系统包管理器策略集合。</param>
public sealed class RuntimeEnvironmentService(
    IWorkspaceStore store,
    IExternalProcessRunner? processRunner = null,
    IEnumerable<IPackageManagerStrategy>? packageManagers = null)
{
    private const string SettingsKey = "runtime_environments";
    private static readonly TimeSpan probeTimeout = TimeSpan.FromSeconds(5);
    private static readonly TimeSpan installTimeout = TimeSpan.FromMinutes(5);

    private static readonly RuntimeEnvironmentSpec[] runtimeSpecs =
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

    private readonly IExternalProcessRunner _processRunner = processRunner ?? ExternalProcessRunner.Shared;
    private readonly IReadOnlyList<IPackageManagerStrategy> _packageManagers = BuildPackageManagers(packageManagers);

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
                return this.DetectSingleAsync(spec, customPath, cancellationToken);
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
        RuntimeEnvironmentSpec? spec = FindSpec(id);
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

        string json = JsonSerializer.Serialize(customPaths, JsonDefaults.Web);
        await store.SetSettingAsync(SettingsKey, json, cancellationToken).ConfigureAwait(false);
        return await this.DetectSingleAsync(spec, normalized, cancellationToken).ConfigureAwait(false);
    }

    /// <summary>
    /// 解析指定运行环境当前应使用的可执行文件路径（优先使用用户自定义路径，其次回退系统 PATH 探测）。
    /// </summary>
    /// <param name="id">环境标识。</param>
    /// <param name="cancellationToken">取消令牌。</param>
    /// <returns>可执行文件路径或默认命令名。</returns>
    public async Task<string> ResolveExecutableAsync(string id, CancellationToken cancellationToken = default)
    {
        RuntimeEnvironmentSpec? spec = FindSpec(id);
        if (spec is null)
        {
            return this._processRunner.ExecutableLocator.Resolve(id);
        }

        Dictionary<string, string> customPaths = await this.LoadCustomPathsAsync(cancellationToken).ConfigureAwait(false);
        customPaths.TryGetValue(spec.Id, out string? customPath);
        return this.ResolveCandidateExecutable(spec, customPath);
    }

    /// <summary>
    /// 通过当前操作系统包管理器一键安装指定运行环境。
    /// </summary>
    /// <param name="id">环境标识。</param>
    /// <param name="cancellationToken">取消令牌。</param>
    /// <returns>安装结果。</returns>
    public async Task<RuntimeInstallResult> InstallAsync(string id, CancellationToken cancellationToken = default)
    {
        RuntimeEnvironmentSpec? spec = FindSpec(id);
        if (spec is null)
        {
            return new RuntimeInstallResult(false, id, $"不支持的环境标识 '{id}'。");
        }

        PackageInstallPlan? plan = this.ResolveInstallPlan(spec);
        if (plan is null)
        {
            return new RuntimeInstallResult(
                false,
                spec.Id,
                $"当前系统未检测到可用的包管理器，请访问官方页面手动安装 {spec.Name}：{spec.DownloadUrl}");
        }

        try
        {
            ProcessExecutionResult exec = await this._processRunner.RunAsync(
                plan.Executable,
                plan.Arguments,
                workingDirectory: null,
                environmentVariables: null,
                timeout: installTimeout,
                cancellationToken).ConfigureAwait(false);

            if (exec.TimedOut)
            {
                return new RuntimeInstallResult(false, spec.Id, $"安装 {spec.Name} 超时（超过 5 分钟），请检查网络或手动运行：{plan.DisplayCommand}", plan.DisplayCommand);
            }

            string combined = string.Join(
                Environment.NewLine,
                new[] { exec.StandardOutput.Trim(), exec.StandardError.Trim() }.Where(static s => !string.IsNullOrWhiteSpace(s)));
            string tail = combined.Length > 600 ? combined[^600..] : combined;

            if (exec.ExitCode == 0)
            {
                return new RuntimeInstallResult(true, spec.Id, $"已完成 {spec.Name} 安装。", plan.DisplayCommand, tail);
            }

            string reason = string.IsNullOrWhiteSpace(tail) ? $"安装命令退出码为 {exec.ExitCode}。" : tail;
            return new RuntimeInstallResult(false, spec.Id, $"安装 {spec.Name} 失败：{reason}", plan.DisplayCommand, tail);
        }
        catch (Exception ex) when (ex is not OperationCanceledException)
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
            Dictionary<string, string>? parsed = JsonSerializer.Deserialize<Dictionary<string, string>>(raw, JsonDefaults.Web);
            return parsed is null
                ? new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase)
                : new Dictionary<string, string>(parsed, StringComparer.OrdinalIgnoreCase);
        }
        catch (JsonException)
        {
            return new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase);
        }
    }

    private async Task<RuntimeEnvironmentStatus> DetectSingleAsync(
        RuntimeEnvironmentSpec spec,
        string? customPath,
        CancellationToken cancellationToken)
    {
        string executable = this.ResolveCandidateExecutable(spec, customPath);
        PackageInstallPlan? plan = this.ResolveInstallPlan(spec);

        bool available = false;
        string? version = null;

        try
        {
            string[] args = string.IsNullOrWhiteSpace(spec.VersionArguments)
                ? []
                : spec.VersionArguments.Split(' ', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries);

            ProcessExecutionResult exec = await this._processRunner.RunAsync(
                executable,
                args,
                workingDirectory: null,
                environmentVariables: null,
                timeout: probeTimeout,
                cancellationToken).ConfigureAwait(false);

            if (!exec.TimedOut && exec.ExitCode == 0)
            {
                available = true;
                string rawOutput = !string.IsNullOrWhiteSpace(exec.StandardOutput) ? exec.StandardOutput : exec.StandardError;
                version = rawOutput
                    .Split(['\r', '\n'], StringSplitOptions.RemoveEmptyEntries)
                    .FirstOrDefault()?.Trim() ?? "installed";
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

    private string ResolveCandidateExecutable(RuntimeEnvironmentSpec spec, string? customPath)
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
            string resolved = this._processRunner.ExecutableLocator.Resolve(cmd);
            if (Path.IsPathRooted(resolved) && File.Exists(resolved))
            {
                return resolved;
            }
        }

        return spec.CommandNames[0];
    }

    private PackageInstallPlan? ResolveInstallPlan(RuntimeEnvironmentSpec spec)
    {
        foreach (IPackageManagerStrategy strategy in this._packageManagers)
        {
            PackageInstallPlan? plan = strategy.TryCreateInstallPlan(spec, this._processRunner.ExecutableLocator);
            if (plan is not null)
            {
                return plan;
            }
        }

        return null;
    }

    private static RuntimeEnvironmentSpec? FindSpec(string id)
    {
        return runtimeSpecs.FirstOrDefault(s => string.Equals(s.Id, id.Trim(), StringComparison.OrdinalIgnoreCase));
    }

    private static List<IPackageManagerStrategy> BuildPackageManagers(IEnumerable<IPackageManagerStrategy>? customManagers)
    {
        List<IPackageManagerStrategy> list = [];
        if (customManagers is not null)
        {
            list.AddRange(customManagers);
        }

        if (!list.Any(static s => s is HomebrewPackageManagerStrategy))
        {
            list.Add(new HomebrewPackageManagerStrategy());
        }

        if (!list.Any(static s => s is WingetPackageManagerStrategy))
        {
            list.Add(new WingetPackageManagerStrategy());
        }

        return list;
    }
}
