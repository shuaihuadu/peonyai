// Copyright (c) ShuaiHua Du. All rights reserved.

using System.Collections.Concurrent;
using System.Diagnostics;
using System.Runtime.InteropServices;
using System.Text;
using System.Text.Json;
using System.Text.RegularExpressions;
using PeonyAI.Abstractions.Agents;
using PeonyAI.Abstractions.Processes;
using PeonyAI.Extensions;
using PeonyAI.Storage;

namespace PeonyAI.Agents;

/// <summary>
/// 表示外部智能体运行时的版本更新检查结果。
/// </summary>
/// <param name="AgentId">智能体标识。</param>
/// <param name="CurrentVersion">本机解析出的语义版本号。</param>
/// <param name="LatestVersion">npm 官方源上的最新语义版本号。</param>
/// <param name="HasUpdate">是否存在可更新的新版本。</param>
public sealed record AgentUpdateInfo(
    string AgentId,
    string? CurrentVersion,
    string? LatestVersion,
    bool HasUpdate);

/// <summary>
/// 表示执行外部智能体运行时安装或更新后的结果。
/// </summary>
/// <param name="Success">是否安装成功。</param>
/// <param name="AgentId">目标智能体标识。</param>
/// <param name="Message">面向用户的结果说明。</param>
/// <param name="Command">实际执行的安装命令摘要。</param>
/// <param name="Output">安装命令输出的尾部摘要。</param>
public sealed record AgentInstallResult(
    bool Success,
    string AgentId,
    string Message,
    string? Command = null,
    string? Output = null);

/// <summary>
/// 负责在本地环境检测版本更新、安装或升级支持的外部智能体运行时 CLI（如 Codex、Claude Code、GitHub Copilot、Pi Agent）。
/// </summary>
/// <param name="runtimeEnvironmentService">可选的本机运行环境解析服务，用于优先采用用户自定义的 npm 路径。</param>
/// <param name="httpClientFactory">可选的 HTTP 客户端工厂，用于查询 npm 官方最新版本号。</param>
/// <param name="store">可选的本地 SQLite 存储，用于持久化已安装外部智能体的首选可执行路径。</param>
public sealed partial class AgentRuntimeInstaller(
    RuntimeEnvironmentService? runtimeEnvironmentService = null,
    IHttpClientFactory? httpClientFactory = null,
    PeonySqliteStore? store = null)
{
    private const string PreferredExecutablesSettingsKey = "preferred_agent_executables";
    private static readonly TimeSpan installTimeout = TimeSpan.FromMinutes(3);
    private static readonly TimeSpan registryCacheTtl = TimeSpan.FromMinutes(10);
    private static readonly TimeSpan registryRequestTimeout = TimeSpan.FromSeconds(4);
    private static readonly JsonSerializerOptions settingsJsonOptions = new(JsonSerializerDefaults.Web);

    private readonly ConcurrentDictionary<string, (string Version, DateTimeOffset FetchedAt)> _latestVersionCache = new(StringComparer.OrdinalIgnoreCase);

    /// <summary>
    /// 在宿主启动时从 SQLite 加载已记录的外部智能体首选可执行文件路径，防止被 PATH 中靠前的旧副本遮蔽。
    /// </summary>
    /// <param name="cancellationToken">取消令牌。</param>
    /// <returns>异步任务。</returns>
    public async Task LoadPreferredExecutablesAsync(CancellationToken cancellationToken = default)
    {
        if (store is null)
        {
            return;
        }

        string? raw = await store.GetSettingAsync(PreferredExecutablesSettingsKey, cancellationToken).ConfigureAwait(false);
        if (string.IsNullOrWhiteSpace(raw))
        {
            return;
        }

        try
        {
            Dictionary<string, string>? saved = JsonSerializer.Deserialize<Dictionary<string, string>>(raw, settingsJsonOptions);
            if (saved is null)
            {
                return;
            }

            foreach (KeyValuePair<string, string> pair in saved)
            {
                if (!string.IsNullOrWhiteSpace(pair.Key)
                    && !string.IsNullOrWhiteSpace(pair.Value)
                    && File.Exists(pair.Value))
                {
                    ExternalCliProcessRunner.RegisterPreferredExecutable(pair.Key, pair.Value);
                }
            }
        }
        catch (JsonException)
        {
            // Ignore malformed persisted executable map.
        }
    }

    /// <summary>
    /// 查询指定外部智能体是否支持通过内置包管理器一键安装最新版。
    /// </summary>
    /// <param name="agentId">智能体标识。</param>
    /// <param name="packageName">对应的 npm 包名。</param>
    /// <returns>支持一键安装时返回 <see langword="true"/>。</returns>
    public static bool TryGetNpmPackage(string agentId, out string packageName)
    {
        switch (agentId.Trim().ToLowerInvariant())
        {
            case "codex":
                packageName = "@openai/codex@latest";
                return true;
            case "claude-code":
                packageName = "@anthropic-ai/claude-code@latest";
                return true;
            case "github-copilot":
                packageName = "@github/copilot@latest";
                return true;
            case "pi-agent":
                packageName = "@mariozechner/pi-coding-agent@latest";
                return true;
            default:
                packageName = string.Empty;
                return false;
        }
    }

    /// <summary>
    /// 安装或更新指定外部智能体运行时至最新版本。
    /// </summary>
    /// <param name="agentId">智能体标识。</param>
    /// <param name="cancellationToken">取消令牌。</param>
    /// <returns>安装结果。</returns>
    public async Task<AgentInstallResult> InstallLatestAsync(string agentId, CancellationToken cancellationToken = default)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(agentId);
        string normalized = agentId.Trim().ToLowerInvariant();

        if (normalized == "peony")
        {
            return new AgentInstallResult(true, normalized, "Peony 是默认内置智能体，无需单独安装。");
        }

        if (normalized == "antigravity")
        {
            AgentInstallResult installResult = await InstallAntigravityCliAsync(cancellationToken).ConfigureAwait(false);
            if (installResult.Success)
            {
                this._latestVersionCache.TryRemove(normalized, out _);
            }

            return installResult;
        }

        if (normalized == "acp")
        {
            return new AgentInstallResult(
                false,
                normalized,
                "ACP 为通用协议适配器，请在环境变量 PEONYAI_ACP_COMMAND 中配置任意兼容 ACP 的本机可执行命令。");
        }

        if (!TryGetNpmPackage(normalized, out string packageName))
        {
            return new AgentInstallResult(false, normalized, $"暂不支持自动安装智能体 '{agentId}'。");
        }

        string npmExecutable = runtimeEnvironmentService is not null
            ? await runtimeEnvironmentService.ResolveExecutableAsync("npm", cancellationToken).ConfigureAwait(false)
            : ExternalCliProcessRunner.ResolveExecutable("npm");
        string displayCommand = $"npm install -g {packageName}";

        ProcessStartInfo startInfo = new()
        {
            FileName = npmExecutable,
            RedirectStandardOutput = true,
            RedirectStandardError = true,
            UseShellExecute = false,
            CreateNoWindow = true,
            StandardOutputEncoding = Encoding.UTF8,
            StandardErrorEncoding = Encoding.UTF8,
        };
        startInfo.ArgumentList.Add("install");
        startInfo.ArgumentList.Add("-g");
        startInfo.ArgumentList.Add(packageName);

        using CancellationTokenSource timeoutCts = CancellationTokenSource.CreateLinkedTokenSource(cancellationToken);
        timeoutCts.CancelAfter(installTimeout);

        try
        {
            using Process? process = Process.Start(startInfo);
            if (process is null)
            {
                return new AgentInstallResult(false, normalized, "未能启动 npm 进程，请确认本机已安装 Node.js 与 npm。", displayCommand);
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
                this._latestVersionCache.TryRemove(normalized, out _);
                await this.PinInstalledNpmBinaryAsync(normalized, npmExecutable, cancellationToken).ConfigureAwait(false);
                return new AgentInstallResult(true, normalized, $"已安装或更新至最新版本（{packageName}）。", displayCommand, tail);
            }

            string reason = string.IsNullOrWhiteSpace(tail)
                ? $"安装命令退出码为 {process.ExitCode}。"
                : tail;
            return new AgentInstallResult(false, normalized, $"安装失败：{reason}", displayCommand, tail);
        }
        catch (OperationCanceledException) when (!cancellationToken.IsCancellationRequested)
        {
            return new AgentInstallResult(false, normalized, "安装超时（超过 3 分钟），请检查网络连接或手动运行安装命令。", displayCommand);
        }
        catch (Exception ex)
        {
            return new AgentInstallResult(false, normalized, $"无法执行安装（请确认已安装 Node.js / npm）：{ex.Message}", displayCommand);
        }
    }

    /// <summary>
    /// 批量检查已注册外部智能体的 npm 最新版本并与本机版本比对。
    /// </summary>
    /// <param name="statuses">当前已注册的智能体状态列表。</param>
    /// <param name="cancellationToken">取消令牌。</param>
    /// <returns>按智能体标识索引的更新检查结果字典。</returns>
    public async Task<IReadOnlyDictionary<string, AgentUpdateInfo>> CheckUpdatesAsync(
        IReadOnlyList<RegisteredAgentStatus> statuses,
        CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(statuses);
        List<Task<AgentUpdateInfo>> tasks = [];

        foreach (RegisteredAgentStatus status in statuses)
        {
            string id = status.Descriptor.Id;
            if (string.Equals(id, "antigravity", StringComparison.OrdinalIgnoreCase))
            {
                tasks.Add(this.CheckAntigravityUpdateAsync(id, status.Availability, cancellationToken));
                continue;
            }

            if (!TryGetNpmPackage(id, out string packageWithTag))
            {
                continue;
            }

            tasks.Add(this.CheckSingleUpdateAsync(id, packageWithTag, status.Availability, cancellationToken));
        }

        AgentUpdateInfo[] results = await Task.WhenAll(tasks).ConfigureAwait(false);
        return results.ToDictionary(static r => r.AgentId, StringComparer.OrdinalIgnoreCase);
    }

    /// <summary>
    /// 从 CLI 版本输出文本中提取语义化版本号（如 <c>2.1.337 (Claude Code)</c> → <c>2.1.337</c>）。
    /// </summary>
    /// <param name="rawVersion">原始版本字符串。</param>
    /// <returns>提取出的语义化版本号；无法提取时返回 <see langword="null"/>。</returns>
    public static string? ExtractSemVer(string? rawVersion)
    {
        if (string.IsNullOrWhiteSpace(rawVersion))
        {
            return null;
        }

        Match match = SemVerRegex().Match(rawVersion);
        return match.Success ? match.Groups[1].Value : null;
    }

    /// <summary>
    /// 判断远端最新版本是否高于本机已安装版本。
    /// </summary>
    /// <param name="currentRaw">本机版本字符串。</param>
    /// <param name="latestRaw">远端最新版本字符串。</param>
    /// <returns>若远端版本更高则返回 <see langword="true"/>。</returns>
    public static bool IsNewerVersion(string? currentRaw, string? latestRaw)
    {
        string? current = ExtractSemVer(currentRaw);
        string? latest = ExtractSemVer(latestRaw);
        if (string.IsNullOrWhiteSpace(current) || string.IsNullOrWhiteSpace(latest))
        {
            return false;
        }

        if (string.Equals(current, latest, StringComparison.OrdinalIgnoreCase))
        {
            return false;
        }

        string[] curParts = current.Split('-', 2);
        string[] latParts = latest.Split('-', 2);
        if (!Version.TryParse(curParts[0], out Version? curVer) || !Version.TryParse(latParts[0], out Version? latVer))
        {
            return !string.Equals(current, latest, StringComparison.OrdinalIgnoreCase);
        }

        int coreCmp = latVer.CompareTo(curVer);
        if (coreCmp != 0)
        {
            return coreCmp > 0;
        }

        bool curIsPre = curParts.Length > 1;
        bool latIsPre = latParts.Length > 1;
        if (curIsPre && !latIsPre)
        {
            return true;
        }

        if (!curIsPre && latIsPre)
        {
            return false;
        }

        return string.Compare(latParts[1], curParts[1], StringComparison.OrdinalIgnoreCase) > 0;
    }

    private async Task<AgentUpdateInfo> CheckAntigravityUpdateAsync(
        string agentId,
        AgentAvailability availability,
        CancellationToken cancellationToken)
    {
        string? currentVersion = ExtractSemVer(availability.Version);
        string? latestVersion = await this.FetchLatestAntigravityVersionAsync(agentId, cancellationToken).ConfigureAwait(false);
        bool hasUpdate = availability.IsAvailable && IsNewerVersion(currentVersion, latestVersion);
        return new AgentUpdateInfo(agentId, currentVersion, latestVersion, hasUpdate);
    }

    private async Task<string?> FetchLatestAntigravityVersionAsync(
        string agentId,
        CancellationToken cancellationToken)
    {
        if (this._latestVersionCache.TryGetValue(agentId, out (string Version, DateTimeOffset FetchedAt) cached)
            && DateTimeOffset.UtcNow - cached.FetchedAt < registryCacheTtl)
        {
            return cached.Version;
        }

        string os = OperatingSystem.IsMacOS() ? "darwin" : OperatingSystem.IsWindows() ? "win32" : "linux";
        string arch = RuntimeInformation.OSArchitecture == Architecture.Arm64 ? "arm64" : "x64";
        string manifestUrl = $"https://antigravity-cli-auto-updater-974169037036.us-central1.run.app/manifests/{os}_{arch}.json";

        try
        {
            using CancellationTokenSource timeoutCts = CancellationTokenSource.CreateLinkedTokenSource(cancellationToken);
            timeoutCts.CancelAfter(registryRequestTimeout);

            using HttpClient? fallbackClient = httpClientFactory is null ? new HttpClient() : null;
            HttpClient client = httpClientFactory?.CreateClient("npm-registry") ?? fallbackClient!;
            using HttpResponseMessage response = await client.GetAsync(new Uri(manifestUrl), timeoutCts.Token).ConfigureAwait(false);
            if (!response.IsSuccessStatusCode)
            {
                return null;
            }

            await using Stream stream = await response.Content.ReadAsStreamAsync(timeoutCts.Token).ConfigureAwait(false);
            using JsonDocument doc = await JsonDocument.ParseAsync(stream, cancellationToken: timeoutCts.Token).ConfigureAwait(false);
            string? version = doc.RootElement.TryGetProperty("version", out JsonElement verProp)
                ? verProp.GetString()
                : null;
            if (!string.IsNullOrWhiteSpace(version))
            {
                this._latestVersionCache[agentId] = (version, DateTimeOffset.UtcNow);
            }

            return version;
        }
        catch (Exception)
        {
            return null;
        }
    }

    private async Task<AgentUpdateInfo> CheckSingleUpdateAsync(
        string agentId,
        string packageWithTag,
        AgentAvailability availability,
        CancellationToken cancellationToken)
    {
        string? currentVersion = ExtractSemVer(availability.Version);
        string? latestVersion = await this.FetchLatestNpmVersionAsync(agentId, packageWithTag, cancellationToken).ConfigureAwait(false);
        bool hasUpdate = availability.IsAvailable && IsNewerVersion(currentVersion, latestVersion);
        return new AgentUpdateInfo(agentId, currentVersion, latestVersion, hasUpdate);
    }

    private async Task<string?> FetchLatestNpmVersionAsync(
        string agentId,
        string packageWithTag,
        CancellationToken cancellationToken)
    {
        if (this._latestVersionCache.TryGetValue(agentId, out (string Version, DateTimeOffset FetchedAt) cached)
            && DateTimeOffset.UtcNow - cached.FetchedAt < registryCacheTtl)
        {
            return cached.Version;
        }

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
            string? version = doc.RootElement.TryGetProperty("version", out JsonElement verProp)
                ? verProp.GetString()
                : null;
            if (!string.IsNullOrWhiteSpace(version))
            {
                this._latestVersionCache[agentId] = (version, DateTimeOffset.UtcNow);
            }

            return version;
        }
        catch (Exception)
        {
            return null;
        }
    }

    private static async Task<AgentInstallResult> InstallAntigravityCliAsync(CancellationToken cancellationToken)
    {
        ProcessStartInfo startInfo;
        string displayCommand;

        if (OperatingSystem.IsWindows())
        {
            displayCommand = "irm https://antigravity.google/cli/install.ps1 | iex";
            startInfo = new ProcessStartInfo
            {
                FileName = ExternalCliProcessRunner.ResolveExecutable("powershell"),
                RedirectStandardOutput = true,
                RedirectStandardError = true,
                UseShellExecute = false,
                CreateNoWindow = true,
                StandardOutputEncoding = Encoding.UTF8,
                StandardErrorEncoding = Encoding.UTF8,
            };
            startInfo.ArgumentList.Add("-NoProfile");
            startInfo.ArgumentList.Add("-ExecutionPolicy");
            startInfo.ArgumentList.Add("Bypass");
            startInfo.ArgumentList.Add("-Command");
            startInfo.ArgumentList.Add(displayCommand);
        }
        else
        {
            displayCommand = "curl -fsSL https://antigravity.google/cli/install.sh | bash";
            startInfo = new ProcessStartInfo
            {
                FileName = "/bin/bash",
                RedirectStandardOutput = true,
                RedirectStandardError = true,
                UseShellExecute = false,
                CreateNoWindow = true,
                StandardOutputEncoding = Encoding.UTF8,
                StandardErrorEncoding = Encoding.UTF8,
            };
            startInfo.ArgumentList.Add("-c");
            startInfo.ArgumentList.Add(displayCommand);
        }

        using CancellationTokenSource timeoutCts = CancellationTokenSource.CreateLinkedTokenSource(cancellationToken);
        timeoutCts.CancelAfter(installTimeout);

        try
        {
            using Process? process = Process.Start(startInfo);
            if (process is null)
            {
                return new AgentInstallResult(false, "antigravity", "未能启动 Google Antigravity CLI 官方安装脚本。", displayCommand);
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
                return new AgentInstallResult(true, "antigravity", "已安装或更新 Google Antigravity CLI（agy）。", displayCommand, tail);
            }

            string reason = string.IsNullOrWhiteSpace(tail)
                ? $"安装脚本退出码为 {process.ExitCode}。"
                : tail;
            return new AgentInstallResult(false, "antigravity", $"安装失败：{reason}", displayCommand, tail);
        }
        catch (OperationCanceledException) when (!cancellationToken.IsCancellationRequested)
        {
            return new AgentInstallResult(false, "antigravity", "安装超时（超过 3 分钟），请检查网络连接或手动运行安装命令。", displayCommand);
        }
        catch (Exception ex)
        {
            return new AgentInstallResult(false, "antigravity", $"无法执行官方安装脚本：{ex.Message}", displayCommand);
        }
    }

    private async Task PinInstalledNpmBinaryAsync(
        string agentId,
        string npmExecutable,
        CancellationToken cancellationToken)
    {
        string? cliName = agentId switch
        {
            "codex" => "codex",
            "claude-code" => "claude",
            "github-copilot" => "copilot",
            "pi-agent" => "pi",
            _ => null,
        };
        if (string.IsNullOrWhiteSpace(cliName))
        {
            return;
        }

        string? npmDir = Path.IsPathRooted(npmExecutable) ? Path.GetDirectoryName(npmExecutable) : null;
        if (string.IsNullOrWhiteSpace(npmDir))
        {
            return;
        }

        string[] extensions = OperatingSystem.IsWindows() ? [".cmd", ".exe", ".bat", ""] : [""];
        string? foundPath = null;
        foreach (string ext in extensions)
        {
            string candidate = Path.Combine(npmDir, cliName + ext);
            if (File.Exists(candidate))
            {
                foundPath = candidate;
                break;
            }
        }

        if (string.IsNullOrWhiteSpace(foundPath))
        {
            return;
        }

        ExternalCliProcessRunner.RegisterPreferredExecutable(cliName, foundPath);

        if (store is null)
        {
            return;
        }

        Dictionary<string, string> saved = new(StringComparer.OrdinalIgnoreCase);
        string? raw = await store.GetSettingAsync(PreferredExecutablesSettingsKey, cancellationToken).ConfigureAwait(false);
        if (!string.IsNullOrWhiteSpace(raw))
        {
            try
            {
                Dictionary<string, string>? existing = JsonSerializer.Deserialize<Dictionary<string, string>>(raw, settingsJsonOptions);
                if (existing is not null)
                {
                    foreach (KeyValuePair<string, string> pair in existing)
                    {
                        saved[pair.Key] = pair.Value;
                    }
                }
            }
            catch (JsonException)
            {
                // Overwrite corrupted JSON.
            }
        }

        saved[cliName] = foundPath;
        string serialized = JsonSerializer.Serialize(saved, settingsJsonOptions);
        await store.SetSettingAsync(PreferredExecutablesSettingsKey, serialized, cancellationToken).ConfigureAwait(false);
    }

    [GeneratedRegex(@"\b(\d+\.\d+\.\d+(?:-[0-9A-Za-z.-]+)?)\b", RegexOptions.CultureInvariant)]
    private static partial Regex SemVerRegex();
}
