// Copyright (c) ShuaiHua Du. All rights reserved.

namespace PeonyAI;

/// <summary>
/// 基于 npm 全局包安装与 npmjs 官方注册表查询的运行时安装策略。
/// </summary>
/// <param name="processRunner">外部进程运行器。</param>
/// <param name="runtimeEnvironmentService">可选的本机运行环境解析服务，用于优先采用用户自定义的 npm 路径。</param>
/// <param name="httpClientFactory">可选的 HTTP 客户端工厂。</param>
public sealed class NpmRuntimeInstallerStrategy(
    IExternalProcessRunner processRunner,
    RuntimeEnvironmentService? runtimeEnvironmentService = null,
    IHttpClientFactory? httpClientFactory = null) : IIntegratedAgentInstaller
{
    private static readonly TimeSpan installTimeout = TimeSpan.FromMinutes(3);
    private static readonly TimeSpan registryRequestTimeout = TimeSpan.FromSeconds(4);

    /// <inheritdoc />
    public bool CanHandle(IIntegratedAgentPackageDescriptor descriptor)
    {
        ArgumentNullException.ThrowIfNull(descriptor);
        return string.Equals(descriptor.InstallKind, "npm", StringComparison.OrdinalIgnoreCase)
            && !string.IsNullOrWhiteSpace(descriptor.PackageName);
    }

    /// <inheritdoc />
    public async Task<(IntegratedAgentInstallResult Result, string? InstalledExecutablePath)> InstallAsync(
        IIntegratedAgentPackageDescriptor descriptor,
        CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(descriptor);
        string packageName = descriptor.PackageName!;
        string displayCommand = $"npm install -g {packageName}";

        string npmExecutable = runtimeEnvironmentService is not null
            ? await runtimeEnvironmentService.ResolveExecutableAsync("npm", cancellationToken).ConfigureAwait(false)
            : processRunner.ExecutableLocator.Resolve("npm");

        try
        {
            ProcessExecutionResult exec = await processRunner.RunAsync(
                npmExecutable,
                ["install", "-g", packageName],
                workingDirectory: null,
                environmentVariables: null,
                timeout: installTimeout,
                cancellationToken).ConfigureAwait(false);

            if (exec.TimedOut)
            {
                return (new IntegratedAgentInstallResult(false, descriptor.AgentId, "安装超时（超过 3 分钟），请检查网络连接或手动运行安装命令。", displayCommand), null);
            }

            string tail = TrimTail(exec.StandardOutput, exec.StandardError);
            if (exec.ExitCode == 0)
            {
                string? installedBinary = FindInstalledBinary(descriptor.ExecutableName, npmExecutable);
                return (
                    new IntegratedAgentInstallResult(true, descriptor.AgentId, $"已安装或更新至最新版本（{packageName}）。", displayCommand, tail),
                    installedBinary);
            }

            string reason = string.IsNullOrWhiteSpace(tail) ? $"安装命令退出码为 {exec.ExitCode}。" : tail;
            return (new IntegratedAgentInstallResult(false, descriptor.AgentId, $"安装失败：{reason}", displayCommand, tail), null);
        }
        catch (Exception ex) when (ex is not OperationCanceledException)
        {
            return (new IntegratedAgentInstallResult(false, descriptor.AgentId, $"无法执行安装（请确认已安装 Node.js / npm）：{ex.Message}", displayCommand), null);
        }
    }

    /// <inheritdoc />
    public async Task<string?> FetchLatestVersionAsync(
        IIntegratedAgentPackageDescriptor descriptor,
        CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(descriptor);
        string packageWithTag = descriptor.PackageName!;
        string packageName = packageWithTag.EndsWith("@latest", StringComparison.OrdinalIgnoreCase)
            ? packageWithTag[..^"@latest".Length]
            : packageWithTag;

        try
        {
            using CancellationTokenSource timeoutCts = CancellationTokenSource.CreateLinkedTokenSource(cancellationToken);
            timeoutCts.CancelAfter(registryRequestTimeout);

            using HttpClient? fallbackClient = httpClientFactory is null ? new HttpClient() : null;
            HttpClient client = httpClientFactory?.CreateClient("npm-registry") ?? fallbackClient!;
            using HttpResponseMessage response = await client
                .GetAsync(new Uri($"https://registry.npmjs.org/{packageName}/latest"), timeoutCts.Token)
                .ConfigureAwait(false);
            if (!response.IsSuccessStatusCode)
            {
                return null;
            }

            await using Stream stream = await response.Content.ReadAsStreamAsync(timeoutCts.Token).ConfigureAwait(false);
            using JsonDocument doc = await JsonDocument.ParseAsync(stream, cancellationToken: timeoutCts.Token).ConfigureAwait(false);
            return doc.RootElement.TryGetProperty("version", out JsonElement verProp) ? verProp.GetString() : null;
        }
        catch (Exception)
        {
            return null;
        }
    }

    private static string? FindInstalledBinary(string? cliName, string npmExecutable)
    {
        if (string.IsNullOrWhiteSpace(cliName))
        {
            return null;
        }

        string? npmDir = Path.IsPathRooted(npmExecutable) ? Path.GetDirectoryName(npmExecutable) : null;
        if (string.IsNullOrWhiteSpace(npmDir))
        {
            return null;
        }

        string[] extensions = OperatingSystem.IsWindows() ? [".cmd", ".exe", ".bat", ""] : [""];
        foreach (string ext in extensions)
        {
            string candidate = Path.Combine(npmDir, cliName + ext);
            if (File.Exists(candidate))
            {
                return candidate;
            }
        }

        return null;
    }

    private static string TrimTail(string stdout, string stderr)
    {
        string combined = string.Join(
            Environment.NewLine,
            new[] { stdout.Trim(), stderr.Trim() }.Where(static s => !string.IsNullOrWhiteSpace(s)));
        return combined.Length > 600 ? combined[^600..] : combined;
    }
}
