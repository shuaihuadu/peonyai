// Copyright (c) ShuaiHua Du. All rights reserved.

using PeonyAI.Abstractions.Agents;
using PeonyAI.Abstractions.Models;
using PeonyAI.Storage;

namespace PeonyAI.Models;

/// <summary>
/// 根据任务所选模型提供方，为外部智能体运行时（如 Claude Code）解析应注入的子进程环境变量：
/// <list type="bullet">
/// <item><description><see cref="ModelProviderKind.ClaudeMessages"/>：直连官方或 Anthropic Messages 兼容端点。</description></item>
/// <item><description><see cref="ModelProviderKind.OpenAIChatCompletion"/> / <see cref="ModelProviderKind.OpenAICompatible"/>：自动路由至本地宿主内置的 Anthropic Messages 兼容桥接端点。</description></item>
/// </list>
/// </summary>
/// <param name="store">本地 SQLite 存储。</param>
/// <param name="secretStore">进程内模型密钥存储。</param>
/// <param name="hostEndpoint">本地宿主监听地址与认证令牌。</param>
public sealed class ExternalAgentEnvironmentResolver(
    PeonySqliteStore store,
    IModelSecretStore secretStore,
    HostRuntimeEndpoint hostEndpoint)
{
    private const string DefaultAnthropicBaseUrl = "https://api.anthropic.com";
    private const string LocalBridgeFallbackApiKey = "peony-local-bridge";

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

        if (!string.Equals(agentId, "claude-code", StringComparison.OrdinalIgnoreCase)
            || string.IsNullOrWhiteSpace(request.ModelProviderId))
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

        Dictionary<string, string> resolved = new(StringComparer.Ordinal);
        string effectiveModel = !string.IsNullOrWhiteSpace(request.ModelId)
            ? request.ModelId.Trim()
            : provider.DefaultModel.Trim();

        switch (provider.Kind)
        {
            case ModelProviderKind.ClaudeMessages:
            {
                resolved["ANTHROPIC_BASE_URL"] = NormalizeAnthropicBaseUrl(provider.BaseUrl);
                string? apiKey = secretStore.GetSecret(provider.Id);
                if (!string.IsNullOrWhiteSpace(apiKey))
                {
                    resolved["ANTHROPIC_API_KEY"] = apiKey;
                }

                break;
            }

            case ModelProviderKind.OpenAIChatCompletion:
            case ModelProviderKind.OpenAICompatible:
            {
                string hostBase = hostEndpoint.BaseUrl.Trim().TrimEnd('/');
                resolved["ANTHROPIC_BASE_URL"] = $"{hostBase}/compat/anthropic/{Uri.EscapeDataString(provider.Id)}";
                resolved["ANTHROPIC_API_KEY"] = !string.IsNullOrWhiteSpace(hostEndpoint.HostToken)
                    ? hostEndpoint.HostToken
                    : LocalBridgeFallbackApiKey;
                break;
            }

            default:
                return request.EnvironmentVariables;
        }

        if (!string.IsNullOrWhiteSpace(effectiveModel))
        {
            resolved["ANTHROPIC_MODEL"] = effectiveModel;
        }

        if (request.EnvironmentVariables is not null)
        {
            foreach (KeyValuePair<string, string> pair in request.EnvironmentVariables)
            {
                resolved[pair.Key] = pair.Value;
            }
        }

        return resolved;
    }

    private static string NormalizeAnthropicBaseUrl(string? baseUrl)
    {
        string raw = string.IsNullOrWhiteSpace(baseUrl)
            ? DefaultAnthropicBaseUrl
            : baseUrl.Trim().TrimEnd('/');
        if (raw.EndsWith("/v1/messages", StringComparison.OrdinalIgnoreCase))
        {
            return raw[..^"/v1/messages".Length];
        }

        if (raw.EndsWith("/v1", StringComparison.OrdinalIgnoreCase))
        {
            return raw[..^"/v1".Length];
        }

        return raw;
    }
}
