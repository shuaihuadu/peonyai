// Copyright (c) ShuaiHua Du. All rights reserved.

namespace PeonyAI;

/// <summary>
/// 根据模型提供方配置通过 <see cref="IChatClientProvider"/> 策略注册表创建统一的 <see cref="IChatClient"/>。
/// </summary>
/// <param name="secretStore">进程内模型密钥存储。</param>
/// <param name="httpClientFactory">HTTP 客户端工厂。</param>
/// <param name="providers">可选的自定义模型提供方构建策略集合；为空时自动注册内置策略。</param>
public sealed class ChatClientFactory(
    IModelSecretStore secretStore,
    IHttpClientFactory httpClientFactory,
    IEnumerable<IChatClientProvider>? providers = null)
{
    private readonly IReadOnlyDictionary<ModelProviderType, IChatClientProvider> _providers = BuildProviderMap(httpClientFactory, providers);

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
        if (!Enum.IsDefined(config.Type) || !Enum.IsDefined(config.AuthenticationMethod))
        {
            return (PeonyErrors.UnsupportedModelProvider, "Unsupported provider type or authentication method.");
        }

        if (config.Type != ModelProviderType.AzureOpenAI)
        {
            if (config.AuthenticationMethod != ModelAuthenticationMethod.ApiKey || config.TenantId is not null || config.ClientId is not null || config.SubscriptionId is not null)
            {
                return (PeonyErrors.UnsupportedEntraAuthentication, "Entra authentication is only available for Azure OpenAI.");
            }

            return null;
        }

        if (!Uri.TryCreate(config.BaseUrl, UriKind.Absolute, out Uri? endpoint)
            || endpoint.Scheme != Uri.UriSchemeHttps || !string.IsNullOrEmpty(endpoint.UserInfo)
            || endpoint.AbsolutePath != "/" || !string.IsNullOrEmpty(endpoint.Query) || !string.IsNullOrEmpty(endpoint.Fragment))
        {
            return (PeonyErrors.InvalidAzureEndpoint, "Azure OpenAI requires an HTTPS resource endpoint without a path, query or credentials.");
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

    /// <summary>
    /// 清除指定提供方在所有策略中的客户端与令牌缓存引用。
    /// </summary>
    /// <param name="providerId">提供方标识。</param>
    public void InvalidateProvider(string providerId)
    {
        foreach (IChatClientProvider provider in this._providers.Values)
        {
            provider.Invalidate(providerId);
        }
    }

    /// <summary>
    /// 按指定模型提供方配置构建 <see cref="IChatClient"/>。
    /// </summary>
    /// <param name="config">模型提供方配置。</param>
    /// <param name="overrideModelId">可选覆盖模型名称。</param>
    /// <param name="useResponses">内置 Harness 是否使用 OpenAI Responses；兼容接口保持 Chat Completions。</param>
    /// <returns>统一对话客户端实例。</returns>
    public IChatClient CreateClient(ModelProviderConfig config, string? overrideModelId = null, bool useResponses = false)
    {
        ValidateConfiguration(config);

        string modelId = string.IsNullOrWhiteSpace(overrideModelId) ? config.DefaultModel : overrideModelId.Trim();
        if (string.IsNullOrWhiteSpace(modelId))
        {
            throw new InvalidOperationException($"Model name is required for provider '{config.Name}'.");
        }

        if (!this._providers.TryGetValue(config.Type, out IChatClientProvider? provider))
        {
            throw new NotSupportedException($"Unsupported model provider type: {config.Type}.");
        }

        string? apiKey = secretStore.GetSecret(config.Id);
        return provider.CreateClient(config, apiKey, modelId, useResponses);
    }

    /// <summary>
    /// 测试指定模型提供方的连通性。
    /// </summary>
    /// <param name="config">模型提供方配置。</param>
    /// <param name="cancellationToken">取消令牌。</param>
    /// <returns>连通性测试结果。</returns>
    public async Task<ModelConnectionTestResult> TestConnectionAsync(
        ModelProviderConfig config,
        CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(config);
        try
        {
            using IChatClient client = this.CreateClient(config);
            ChatOptions options = new() { MaxOutputTokens = 16 };
            ChatResponse response = await client.GetResponseAsync(
                [new ChatMessage(ChatRole.User, "Reply with OK.")],
                options,
                cancellationToken).ConfigureAwait(false);
            return new ModelConnectionTestResult(true, response.Text ?? "OK");
        }
        catch (OperationCanceledException) when (cancellationToken.IsCancellationRequested)
        {
            throw;
        }
        catch (Exception ex)
        {
            string message = this._providers.TryGetValue(config.Type, out IChatClientProvider? provider)
                ? provider.MapConnectionError(config, ex)
                : ex.Message;
            return new ModelConnectionTestResult(false, message);
        }
    }

    private static Dictionary<ModelProviderType, IChatClientProvider> BuildProviderMap(
        IHttpClientFactory httpClientFactory,
        IEnumerable<IChatClientProvider>? customProviders)
    {
        Dictionary<ModelProviderType, IChatClientProvider> map = new()
        {
            [ModelProviderType.OpenAIChatCompletion] = new OpenAIChatClientProvider(
                httpClientFactory,
                ModelProviderType.OpenAIChatCompletion,
                requireApiKey: true,
                allowResponsesApi: true),
            [ModelProviderType.OpenAICompatible] = new OpenAIChatClientProvider(
                httpClientFactory,
                ModelProviderType.OpenAICompatible,
                requireApiKey: false,
                allowResponsesApi: false),
            [ModelProviderType.ClaudeMessages] = new ClaudeMessagesChatClientProvider(httpClientFactory),
            [ModelProviderType.AzureOpenAI] = new AzureOpenAIChatClientProvider(httpClientFactory),
        };

        if (customProviders is not null)
        {
            foreach (IChatClientProvider provider in customProviders)
            {
                map[provider.ProviderType] = provider;
            }
        }

        return map;
    }
}
