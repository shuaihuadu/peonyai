// Copyright (c) ShuaiHua Du. All rights reserved.

using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Logging.Abstractions;

namespace PeonyAI;

/// <summary>
/// 通过策略注册表与包描述符统一编排外部智能体运行时 CLI 的版本检测、安装/升级与首选可执行路径持久化。
/// </summary>
/// <param name="runtimeEnvironmentService">可选的本机运行环境解析服务，用于优先采用用户自定义的 npm 路径。</param>
/// <param name="httpClientFactory">可选的 HTTP 客户端工厂，用于查询远端最新版本号。</param>
/// <param name="store">可选的工作空间持久化契约，用于持久化已安装外部智能体的首选可执行路径。</param>
/// <param name="processRunner">可选的外部进程运行器。</param>
/// <param name="descriptors">可选的运行时安装包描述符集合（由各外部适配器插件自注册）。</param>
/// <param name="strategies">可选的安装策略集合。</param>
/// <param name="logger">记录安装结果和设置读取故障；为空时不输出日志。</param>
public sealed partial class AgentRuntimeInstaller(
    RuntimeEnvironmentService? runtimeEnvironmentService = null,
    IHttpClientFactory? httpClientFactory = null,
    IAppSettingsStore? store = null,
    IExternalProcessRunner? processRunner = null,
    IEnumerable<IntegratedAgentPackageDescriptor>? descriptors = null,
    IEnumerable<IIntegratedAgentInstaller>? strategies = null,
    ILogger<AgentRuntimeInstaller>? logger = null)
{
    private const string PreferredExecutablesSettingsKey = "preferred_agent_executables";
    private static readonly TimeSpan registryCacheTtl = TimeSpan.FromMinutes(10);

    private static readonly IntegratedAgentPackageDescriptor[] defaultDescriptors =
    [
        new("peony", "builtin", ManualGuidance: "Peony 是默认内置智能体，无需单独安装。"),
        new("codex", "npm", "@openai/codex@latest", "codex"),
        new("claude-code", "npm", "@anthropic-ai/claude-code@latest", "claude"),
        new("github-copilot", "npm", "@github/copilot@latest", "copilot"),
        new("pi-agent", "npm", "@mariozechner/pi-coding-agent@latest", "pi"),
        new("antigravity", "antigravity-script", ExecutableName: "agy"),
        new("acp", "manual", ManualGuidance: "ACP 为通用协议适配器，请在环境变量 PEONYAI_ACP_COMMAND 中配置任意兼容 ACP 的本机可执行命令。"),
    ];

    private readonly IExternalProcessRunner _processRunner = processRunner ?? ExternalProcessRunner.Shared;
    private readonly Dictionary<string, IntegratedAgentPackageDescriptor> _descriptors = BuildDescriptorMap(descriptors);
    private readonly List<IIntegratedAgentInstaller> _strategies = BuildStrategies(
        processRunner ?? ExternalProcessRunner.Shared,
        runtimeEnvironmentService,
        httpClientFactory,
        strategies);
    private readonly ConcurrentDictionary<string, (string Version, DateTimeOffset FetchedAt)> _latestVersionCache = new(StringComparer.OrdinalIgnoreCase);
    private readonly ILogger<AgentRuntimeInstaller> _logger = logger ?? NullLogger<AgentRuntimeInstaller>.Instance;

    /// <summary>
    /// 创建不输出运行日志的外部智能体运行时安装器。
    /// </summary>
    /// <param name="runtimeEnvironmentService">本机运行环境解析服务；为空时不读取用户自定义路径。</param>
    /// <param name="httpClientFactory">HTTP 客户端工厂；为空时由安装策略创建客户端。</param>
    /// <param name="store">设置存储；为空时不保存首选执行路径。</param>
    /// <param name="processRunner">外部进程运行器；为空时使用默认运行器。</param>
    /// <param name="descriptors">附加的运行时安装描述；为空时只使用内置描述。</param>
    /// <param name="strategies">附加的安装策略；为空时只使用内置策略。</param>
    public AgentRuntimeInstaller(RuntimeEnvironmentService? runtimeEnvironmentService, IHttpClientFactory? httpClientFactory,
        IAppSettingsStore? store, IExternalProcessRunner? processRunner, IEnumerable<IntegratedAgentPackageDescriptor>? descriptors,
        IEnumerable<IIntegratedAgentInstaller>? strategies)
        : this(runtimeEnvironmentService, httpClientFactory, store, processRunner, descriptors, strategies, logger: null)
    {
    }

    /// <summary>
    /// 在宿主启动时从本地存储加载已记录的外部智能体首选可执行文件路径，防止被 PATH 中靠前的旧副本遮蔽。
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
            Dictionary<string, string>? saved = JsonSerializer.Deserialize<Dictionary<string, string>>(raw, JsonDefaults.Web);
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
                    this._processRunner.ExecutableLocator.RegisterPreferred(pair.Key, pair.Value);
                }
            }
        }
        catch (JsonException exception)
        {
            this._logger.LogWarning("Preferred agent executable settings could not be read: {ErrorType}.", exception.GetType().Name);
        }
    }

    /// <summary>
    /// 查询指定外部智能体是否支持通过内置包管理器一键安装最新版。
    /// </summary>
    /// <param name="agentId">智能体标识。</param>
    /// <param name="packageName">对应的 npm 包名；不支持 npm 安装时为空字符串。</param>
    /// <returns>支持一键安装时返回 <see langword="true"/>。</returns>
    public static bool TryGetNpmPackage(string agentId, out string packageName)
    {
        string normalized = agentId.Trim();
        IntegratedAgentPackageDescriptor? match = defaultDescriptors.FirstOrDefault(d =>
            string.Equals(d.AgentId, normalized, StringComparison.OrdinalIgnoreCase)
            && string.Equals(d.InstallKind, "npm", StringComparison.OrdinalIgnoreCase)
            && !string.IsNullOrWhiteSpace(d.PackageName));
        if (match is not null)
        {
            packageName = match.PackageName!;
            return true;
        }

        packageName = string.Empty;
        return false;
    }

    /// <summary>
    /// 安装或更新指定外部智能体运行时至最新版本。
    /// </summary>
    /// <param name="agentId">智能体标识。</param>
    /// <param name="cancellationToken">取消令牌。</param>
    /// <returns>安装结果；内置运行时无需安装，返回成功；需要手工安装或不支持自动安装时返回失败和提示。</returns>
    /// <remarks>安装成功后清除版本查询缓存；若安装策略返回了可执行文件路径，则将它设为首选路径。</remarks>
    public async Task<IntegratedAgentInstallResult> InstallLatestAsync(string agentId, CancellationToken cancellationToken = default)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(agentId);
        string normalized = agentId.Trim().ToLowerInvariant();

        if (!this._descriptors.TryGetValue(normalized, out IntegratedAgentPackageDescriptor? descriptor))
        {
            return new IntegratedAgentInstallResult(false, normalized, $"暂不支持自动安装智能体 '{agentId}'。");
        }

        if (string.Equals(descriptor.InstallKind, "builtin", StringComparison.OrdinalIgnoreCase))
        {
            return new IntegratedAgentInstallResult(true, normalized, descriptor.ManualGuidance ?? "内置智能体无需单独安装。");
        }

        if (string.Equals(descriptor.InstallKind, "manual", StringComparison.OrdinalIgnoreCase))
        {
            return new IntegratedAgentInstallResult(false, normalized, descriptor.ManualGuidance ?? $"请手动配置智能体 '{agentId}'。");
        }

        IIntegratedAgentInstaller? strategy = this._strategies.FirstOrDefault(s => s.CanHandle(descriptor));
        if (strategy is null)
        {
            return new IntegratedAgentInstallResult(false, normalized, $"暂不支持自动安装智能体 '{agentId}'。");
        }

        (IntegratedAgentInstallResult result, string? installedBinary) = await strategy
            .InstallAsync(descriptor, cancellationToken)
            .ConfigureAwait(false);

        if (result.Success)
        {
            this._latestVersionCache.TryRemove(normalized, out _);
            if (!string.IsNullOrWhiteSpace(installedBinary) && !string.IsNullOrWhiteSpace(descriptor.ExecutableName))
            {
                await this.PinPreferredExecutableAsync(descriptor.ExecutableName, installedBinary, cancellationToken).ConfigureAwait(false);
            }

            this._logger.LogInformation("Runtime installation for agent {AgentId} succeeded.", normalized);
        }
        else
        {
            this._logger.LogWarning("Runtime installation for agent {AgentId} failed.", normalized);
        }

        return result;
    }

    /// <summary>
    /// 批量检查已注册外部智能体的最新版本并与本机版本比对。
    /// </summary>
    /// <param name="statuses">当前已注册的智能体状态列表。</param>
    /// <param name="cancellationToken">取消令牌。</param>
    /// <returns>按智能体标识索引的更新检查结果字典。</returns>
    public async Task<IReadOnlyDictionary<string, IntegratedAgentUpdateCheckResult>> CheckUpdatesAsync(
        IReadOnlyList<AgentRegisterStatus> statuses,
        CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(statuses);
        List<Task<IntegratedAgentUpdateCheckResult>> tasks = [];

        foreach (AgentRegisterStatus status in statuses)
        {
            if (!this._descriptors.TryGetValue(status.Descriptor.Id, out IntegratedAgentPackageDescriptor? descriptor))
            {
                continue;
            }

            IIntegratedAgentInstaller? strategy = this._strategies.FirstOrDefault(s => s.CanHandle(descriptor));
            if (strategy is null)
            {
                continue;
            }

            tasks.Add(this.CheckSingleUpdateAsync(descriptor, strategy, status.Availability, cancellationToken));
        }

        IntegratedAgentUpdateCheckResult[] results = await Task.WhenAll(tasks).ConfigureAwait(false);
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

    private async Task<IntegratedAgentUpdateCheckResult> CheckSingleUpdateAsync(
        IntegratedAgentPackageDescriptor descriptor,
        IIntegratedAgentInstaller strategy,
        AgentAvailability availability,
        CancellationToken cancellationToken)
    {
        string? currentVersion = ExtractSemVer(availability.Version);
        string? latestVersion = await this.GetCachedLatestVersionAsync(descriptor, strategy, cancellationToken).ConfigureAwait(false);
        bool hasUpdate = availability.IsAvailable && IsNewerVersion(currentVersion, latestVersion);
        return new IntegratedAgentUpdateCheckResult(descriptor.AgentId, currentVersion, latestVersion, hasUpdate);
    }

    private async Task<string?> GetCachedLatestVersionAsync(
        IntegratedAgentPackageDescriptor descriptor,
        IIntegratedAgentInstaller strategy,
        CancellationToken cancellationToken)
    {
        if (this._latestVersionCache.TryGetValue(descriptor.AgentId, out (string Version, DateTimeOffset FetchedAt) cached)
            && DateTimeOffset.UtcNow - cached.FetchedAt < registryCacheTtl)
        {
            return cached.Version;
        }

        string? version = await strategy.FetchLatestVersionAsync(descriptor, cancellationToken).ConfigureAwait(false);
        if (!string.IsNullOrWhiteSpace(version))
        {
            this._latestVersionCache[descriptor.AgentId] = (version, DateTimeOffset.UtcNow);
        }

        return version;
    }

    private async Task PinPreferredExecutableAsync(string cliName, string foundPath, CancellationToken cancellationToken)
    {
        this._processRunner.ExecutableLocator.RegisterPreferred(cliName, foundPath);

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
                Dictionary<string, string>? existing = JsonSerializer.Deserialize<Dictionary<string, string>>(raw, JsonDefaults.Web);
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
        string serialized = JsonSerializer.Serialize(saved, JsonDefaults.Web);
        await store.SetSettingAsync(PreferredExecutablesSettingsKey, serialized, cancellationToken).ConfigureAwait(false);
    }

    private static Dictionary<string, IntegratedAgentPackageDescriptor> BuildDescriptorMap(
        IEnumerable<IntegratedAgentPackageDescriptor>? customDescriptors)
    {
        Dictionary<string, IntegratedAgentPackageDescriptor> map = new(StringComparer.OrdinalIgnoreCase);
        foreach (IntegratedAgentPackageDescriptor descriptor in defaultDescriptors)
        {
            map[descriptor.AgentId] = descriptor;
        }

        if (customDescriptors is not null)
        {
            foreach (IntegratedAgentPackageDescriptor descriptor in customDescriptors)
            {
                map[descriptor.AgentId] = descriptor;
            }
        }

        return map;
    }

    private static List<IIntegratedAgentInstaller> BuildStrategies(
        IExternalProcessRunner processRunner,
        RuntimeEnvironmentService? runtimeEnvironmentService,
        IHttpClientFactory? httpClientFactory,
        IEnumerable<IIntegratedAgentInstaller>? customStrategies)
    {
        List<IIntegratedAgentInstaller> list = [];
        if (customStrategies is not null)
        {
            list.AddRange(customStrategies);
        }

        if (!list.Any(static s => s is NpmRuntimeInstallerStrategy))
        {
            list.Add(new NpmRuntimeInstallerStrategy(processRunner, runtimeEnvironmentService, httpClientFactory));
        }

        if (!list.Any(static s => s is AntigravityRuntimeInstallerStrategy))
        {
            list.Add(new AntigravityRuntimeInstallerStrategy(processRunner, httpClientFactory));
        }

        return list;
    }

    [GeneratedRegex(@"\b(\d+\.\d+\.\d+(?:-[0-9A-Za-z.-]+)?)\b", RegexOptions.CultureInvariant)]
    private static partial Regex SemVerRegex();
}
