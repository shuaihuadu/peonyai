// Copyright (c) ShuaiHua Du. All rights reserved.

namespace PeonyAI;

/// <summary>
/// 根据任务所选模型提供方，通过 <see cref="IAgentEnvironmentStrategy"/> 策略注册表为外部智能体运行时解析并合并子进程环境变量。
/// </summary>
/// <param name="store">工作空间持久化契约。</param>
/// <param name="secretStore">进程内模型密钥存储。</param>
/// <param name="hostEndpoint">本地宿主监听地址与认证令牌。</param>
/// <param name="strategies">可选的外部运行时环境变量策略集合；为空时使用默认策略。</param>
public sealed class ExternalAgentEnvironmentResolver(
    IModelProviderRepository store,
    IModelSecretStore secretStore,
    HostRuntimeEndpoint hostEndpoint,
    IEnumerable<IAgentEnvironmentStrategy>? strategies = null)
{
    private readonly IReadOnlyList<IAgentEnvironmentStrategy> _strategies = BuildStrategies(secretStore, hostEndpoint, strategies);

    /// <summary>
    /// 为目标外部智能体执行请求解析并合并所需的子进程环境变量。
    /// </summary>
    /// <param name="agentId">目标智能体标识。</param>
    /// <param name="request">任务执行请求。</param>
    /// <param name="cancellationToken">取消令牌。</param>
    /// <returns>合并后的环境变量字典；无需注入时返回原请求环境变量。</returns>
    public async Task<IReadOnlyDictionary<string, string>?> ResolveAsync(
        string agentId,
        AgentRunRequest request,
        CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(request);
        if (string.IsNullOrWhiteSpace(request.ModelProviderId))
        {
            return request.EnvironmentVariables;
        }

        IAgentEnvironmentStrategy? strategy = this._strategies.FirstOrDefault(s => s.CanHandle(agentId));
        if (strategy is null)
        {
            return request.EnvironmentVariables;
        }

        IReadOnlyList<ModelProviderConfig> providers = await store.ListModelProvidersAsync(cancellationToken).ConfigureAwait(false);
        ModelProviderConfig? provider = providers.FirstOrDefault(p =>
            string.Equals(p.Id, request.ModelProviderId, StringComparison.OrdinalIgnoreCase));
        if (provider is null)
        {
            return request.EnvironmentVariables;
        }

        IReadOnlyDictionary<string, string>? strategyEnv = strategy.BuildEnvironment(provider, request);
        if (strategyEnv is null || strategyEnv.Count == 0)
        {
            return request.EnvironmentVariables;
        }

        Dictionary<string, string> resolved = new(strategyEnv, StringComparer.Ordinal);
        if (request.EnvironmentVariables is not null)
        {
            foreach (KeyValuePair<string, string> pair in request.EnvironmentVariables)
            {
                resolved[pair.Key] = pair.Value;
            }
        }

        return resolved;
    }

    private static List<IAgentEnvironmentStrategy> BuildStrategies(
        IModelSecretStore secretStore,
        HostRuntimeEndpoint hostEndpoint,
        IEnumerable<IAgentEnvironmentStrategy>? customStrategies)
    {
        List<IAgentEnvironmentStrategy> list = [];
        if (customStrategies is not null)
        {
            list.AddRange(customStrategies);
        }

        if (!list.Any(static s => s is ClaudeCodeEnvironmentStrategy))
        {
            list.Add(new ClaudeCodeEnvironmentStrategy(secretStore, hostEndpoint));
        }

        return list;
    }
}
