// Copyright (c) ShuaiHua Du. All rights reserved.

namespace PeonyAI;

/// <summary>
/// 根据模型提供方配置通过 <see cref="IChatClientProvider"/> 策略注册表创建统一的 <see cref="IChatClient"/>。
/// </summary>
/// <param name="connectionResolver">独立的连接和认证解析器。</param>
/// <param name="providers">显式注册的模型协议策略。</param>
public sealed class ChatClientFactory(ModelConnectionResolver connectionResolver, IEnumerable<IChatClientProvider> providers)
{
    private readonly Dictionary<ModelApiFormat, IChatClientProvider> _providers = providers.ToDictionary(provider => provider.ApiFormat);

    /// <summary>
    /// 校验提供方与显式认证配置。
    /// </summary>
    /// <param name="config">待校验的非敏感配置。</param>
    public static void ValidateConfiguration(ModelProviderConfig config)
    {
        if (GetConfigurationError(config) is { } failure)
        {
            throw new ArgumentException(failure.Message, nameof(config));
        }
    }

    internal static (ErrorDescriptor Error, string Message)? GetConfigurationError(ModelProviderConfig config)
    {
        ArgumentNullException.ThrowIfNull(config);
        if (!Enum.IsDefined(config.ApiFormat) || !Enum.IsDefined(config.EndpointType) || !Enum.IsDefined(config.AuthenticationMethod))
        {
            return (PeonyErrors.UnsupportedModelProvider, "Unsupported provider type or authentication method.");
        }

        if (config.EndpointType != ModelEndpointType.Custom && config.EndpointType != ModelEndpointType.Azure
            && (config.EndpointType == ModelEndpointType.OpenAI && config.ApiFormat is not (ModelApiFormat.OpenAIChatCompletions or ModelApiFormat.OpenAIResponses)
                || config.EndpointType == ModelEndpointType.Anthropic && config.ApiFormat != ModelApiFormat.AnthropicMessages
                || config.EndpointType == ModelEndpointType.Google && config.ApiFormat != ModelApiFormat.GeminiGenerateContent))
        {
            return (PeonyErrors.UnsupportedModelProvider, "The API format is not supported by the selected endpoint type.");
        }

        if (config.EndpointType != ModelEndpointType.Azure)
        {
            if (config.AuthenticationMethod is not (ModelAuthenticationMethod.ApiKey or ModelAuthenticationMethod.None)
                || config.TenantId is not null || config.ClientId is not null || config.SubscriptionId is not null)
            {
                return (PeonyErrors.UnsupportedEntraAuthentication, "Entra authentication is only available for Azure endpoints.");
            }

            if (config.AuthenticationMethod == ModelAuthenticationMethod.None
                && (config.EndpointType != ModelEndpointType.Custom || config.ApiFormat == ModelApiFormat.GeminiGenerateContent))
            {
                return (PeonyErrors.UnsupportedModelProvider, "None authentication is supported only by custom OpenAI or Anthropic endpoints.");
            }

            if (config.EndpointType == ModelEndpointType.Custom && string.IsNullOrWhiteSpace(config.BaseUrl))
            {
                return (PeonyErrors.UnsupportedModelProvider, "Custom endpoint URL is required.");
            }

            if (config.BaseUrl is not null && (!Uri.TryCreate(config.BaseUrl, UriKind.Absolute, out Uri? customEndpoint)
                || customEndpoint.Scheme is not ("http" or "https") || !string.IsNullOrEmpty(customEndpoint.UserInfo)
                || !string.IsNullOrEmpty(customEndpoint.Query) || !string.IsNullOrEmpty(customEndpoint.Fragment)))
            {
                return (PeonyErrors.UnsupportedModelProvider, "Endpoint must be an HTTP(S) URL without credentials, query or fragment.");
            }

            return null;
        }

        if (config.ApiFormat == ModelApiFormat.GeminiGenerateContent || config.AuthenticationMethod == ModelAuthenticationMethod.None)
        {
            return (PeonyErrors.UnsupportedModelProvider, "Azure does not support this API format and authentication combination.");
        }

        if (!Uri.TryCreate(config.BaseUrl, UriKind.Absolute, out Uri? endpoint)
            || endpoint.Scheme != Uri.UriSchemeHttps || !string.IsNullOrEmpty(endpoint.UserInfo)
            || endpoint.AbsolutePath != "/" || !string.IsNullOrEmpty(endpoint.Query) || !string.IsNullOrEmpty(endpoint.Fragment))
        {
            return (PeonyErrors.InvalidAzureEndpoint, "Azure OpenAI requires an HTTPS resource endpoint without a path, query or credentials.");
        }

        if (config.AuthenticationMethod == ModelAuthenticationMethod.DefaultAzureCredential)
        {
            if (!IsPublicAzureResource(endpoint))
            {
                return (PeonyErrors.InvalidAzureEndpoint, "Default Azure credentials require an official public Azure resource endpoint on the default HTTPS port.");
            }

            if (config.TenantId is not null || config.ClientId is not null || config.SubscriptionId is not null)
            {
                return (PeonyErrors.UnsupportedModelProvider, "Default Azure credentials do not accept explicit tenant, client or subscription IDs.");
            }
        }

        if (string.IsNullOrWhiteSpace(config.DefaultModel))
        {
            return (PeonyErrors.DeploymentRequired, "Azure OpenAI deployment name is required.");
        }

        if (config.AuthenticationMethod == ModelAuthenticationMethod.ClientSecret
            && (!Guid.TryParse(config.TenantId, out _) || !Guid.TryParse(config.ClientId, out _)))
        {
            return (PeonyErrors.InvalidClientIdentity, "Client Secret authentication requires valid tenant and client IDs.");
        }

        if (config.AuthenticationMethod == ModelAuthenticationMethod.AzureCli && config.TenantId is not null
            && !Guid.TryParse(config.TenantId, out _))
        {
            return (PeonyErrors.InvalidTenantId, "Azure CLI tenant ID must be a GUID when specified.");
        }

        if (config.SubscriptionId is not null
            && (config.AuthenticationMethod != ModelAuthenticationMethod.AzureCli || !Guid.TryParse(config.SubscriptionId, out _)))
        {
            return (PeonyErrors.InvalidSubscriptionId, "A valid subscription ID is only available for Azure CLI authentication.");
        }

        return null;
    }

    private static bool IsPublicAzureResource(Uri endpoint) => endpoint.IsDefaultPort && endpoint.HostNameType == UriHostNameType.Dns
        && (endpoint.IdnHost.EndsWith(".openai.azure.com", StringComparison.OrdinalIgnoreCase)
            || endpoint.IdnHost.EndsWith(".cognitiveservices.azure.com", StringComparison.OrdinalIgnoreCase)
            || endpoint.IdnHost.EndsWith(".services.ai.azure.com", StringComparison.OrdinalIgnoreCase));

    /// <summary>
    /// 清除指定提供方在所有策略中的客户端与令牌缓存引用。
    /// </summary>
    /// <param name="providerId">提供方标识。</param>
    public void InvalidateProvider(string providerId)
    {
        connectionResolver.Invalidate(providerId);
    }

    /// <summary>
    /// 按指定模型提供方配置构建 <see cref="IChatClient"/>。
    /// </summary>
    /// <param name="config">模型提供方配置。</param>
    /// <param name="overrideModelId">可选覆盖模型名称。</param>
    /// <returns>统一对话客户端实例。</returns>
    public IChatClient CreateClient(ModelProviderConfig config, string? overrideModelId = null)
    {
        ValidateConfiguration(config);

        string modelId = string.IsNullOrWhiteSpace(overrideModelId) ? config.DefaultModel : overrideModelId.Trim();
        if (string.IsNullOrWhiteSpace(modelId))
        {
            throw new InvalidOperationException($"Model name is required for provider '{config.Name}'.");
        }

        if (!this._providers.TryGetValue(config.ApiFormat, out IChatClientProvider? provider))
        {
            throw new NotSupportedException($"API format strategy is not registered: {config.ApiFormat}.");
        }

        return provider.CreateClient(connectionResolver.Resolve(config), modelId);
    }

}
