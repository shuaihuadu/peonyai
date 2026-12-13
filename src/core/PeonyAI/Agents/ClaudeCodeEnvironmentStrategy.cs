// Copyright (c) ShuaiHua Du. All rights reserved.

namespace PeonyAI;

/// <summary>
/// Claude Code 运行时的环境变量解析策略：支持 Anthropic 直连与 OpenAI/Azure 本地协议桥接。
/// </summary>
/// <param name="secretStore">进程内模型密钥存储。</param>
/// <param name="hostEndpoint">本地宿主监听地址与认证令牌。</param>
public sealed class ClaudeCodeEnvironmentStrategy(
    IModelSecretStore secretStore,
    HostRuntimeEndpoint hostEndpoint) : IAgentEnvironmentStrategy
{
    private const string LocalBridgeFallbackApiKey = "peony-local-bridge";

    /// <inheritdoc />
    public bool CanHandle(string agentId)
    {
        return string.Equals(agentId, "claude-code", StringComparison.OrdinalIgnoreCase);
    }

    /// <inheritdoc />
    public IReadOnlyDictionary<string, string>? BuildEnvironment(ModelProviderConfig provider, AgentRunRequest request)
    {
        ArgumentNullException.ThrowIfNull(provider);
        ArgumentNullException.ThrowIfNull(request);

        Dictionary<string, string> resolved = new(StringComparer.Ordinal);
        switch (provider.ApiFormat)
        {
            case ModelApiFormat.AnthropicMessages when provider.EndpointType != ModelEndpointType.Azure:
            {
                resolved["ANTHROPIC_BASE_URL"] = ClaudeMessagesChatClientProvider.NormalizeAnthropicBaseUrl(provider.BaseUrl);
                string? apiKey = secretStore.GetSecret(provider.Id);
                if (!string.IsNullOrWhiteSpace(apiKey))
                {
                    resolved["ANTHROPIC_API_KEY"] = apiKey;
                }

                break;
            }

            case ModelApiFormat.OpenAIChatCompletions:
            case ModelApiFormat.OpenAIResponses:
            case ModelApiFormat.AnthropicMessages:
            case ModelApiFormat.GeminiGenerateContent:
            {
                string hostBase = hostEndpoint.BaseUrl.Trim().TrimEnd('/');
                resolved["ANTHROPIC_BASE_URL"] = $"{hostBase}/compat/anthropic/{Uri.EscapeDataString(provider.Id)}";
                resolved["ANTHROPIC_API_KEY"] = !string.IsNullOrWhiteSpace(hostEndpoint.HostToken)
                    ? hostEndpoint.HostToken
                    : LocalBridgeFallbackApiKey;
                break;
            }

            default:
                return null;
        }

        string effectiveModel = !string.IsNullOrWhiteSpace(request.ModelId)
            ? request.ModelId.Trim()
            : provider.DefaultModel.Trim();
        if (!string.IsNullOrWhiteSpace(effectiveModel))
        {
            resolved["ANTHROPIC_MODEL"] = effectiveModel;
        }

        return resolved;
    }
}
