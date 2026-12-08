// Copyright (c) ShuaiHua Du. All rights reserved.

using Azure.Core;
using Azure.Identity;
using System.ClientModel.Primitives;

namespace PeonyAI.Models;

/// <summary>
/// 根据模型提供方配置创建统一的 <see cref="IChatClient"/>，支持 OpenAI Chat Completion、Claude Messages（官方 Anthropic SDK）与兼容接口。
/// </summary>
/// <param name="secretStore">进程内模型密钥存储。</param>
/// <param name="httpClientFactory">HTTP 客户端工厂。</param>
public sealed class ChatClientFactory(
    IModelSecretStore secretStore,
    IHttpClientFactory httpClientFactory)
{
    private const string DefaultClaudeBaseUrl = "https://api.anthropic.com";
    private readonly Dictionary<string, AzureClientEntry> _azureClients = new(StringComparer.OrdinalIgnoreCase);
    private readonly object _azureClientLock = new();

    /// <summary>
    /// 校验提供方与显式认证配置。
    /// </summary>
    /// <param name="config">待校验的非敏感配置。</param>
    public static void ValidateConfiguration(ModelProviderConfig config)
    {
        ArgumentNullException.ThrowIfNull(config);
        if (!Enum.IsDefined(config.Type) || !Enum.IsDefined(config.AuthenticationMethod))
        {
            throw new ArgumentException("Unsupported provider type or authentication method.", nameof(config));
        }

        if (config.Type != ModelProviderType.AzureOpenAI)
        {
            if (config.AuthenticationMethod != ModelAuthenticationMethod.ApiKey || config.TenantId is not null || config.ClientId is not null || config.SubscriptionId is not null)
            {
                throw new ArgumentException("Entra authentication is only available for Azure OpenAI.", nameof(config));
            }

            return;
        }

        if (!Uri.TryCreate(config.BaseUrl, UriKind.Absolute, out Uri? endpoint)
            || endpoint.Scheme != Uri.UriSchemeHttps || !string.IsNullOrEmpty(endpoint.UserInfo)
            || endpoint.AbsolutePath != "/" || !string.IsNullOrEmpty(endpoint.Query) || !string.IsNullOrEmpty(endpoint.Fragment))
        {
            throw new ArgumentException("Azure OpenAI requires an HTTPS resource endpoint without a path, query or credentials.", nameof(config));
        }

        if (string.IsNullOrWhiteSpace(config.DefaultModel))
        {
            throw new ArgumentException("Azure OpenAI deployment name is required.", nameof(config));
        }

        if (config.AuthenticationMethod == ModelAuthenticationMethod.ClientSecret
            && (!Guid.TryParse(config.TenantId, out _) || !Guid.TryParse(config.ClientId, out _)))
        {
            throw new ArgumentException("Client Secret authentication requires valid tenant and client IDs.", nameof(config));
        }

        if (config.AuthenticationMethod == ModelAuthenticationMethod.AzureCli && config.TenantId is not null
            && !Guid.TryParse(config.TenantId, out _))
        {
            throw new ArgumentException("Azure CLI tenant ID must be a GUID when specified.", nameof(config));
        }

        if (config.SubscriptionId is not null
            && (config.AuthenticationMethod != ModelAuthenticationMethod.AzureCli || !Guid.TryParse(config.SubscriptionId, out _)))
        {
            throw new ArgumentException("A valid subscription ID is only available for Azure CLI authentication.", nameof(config));
        }
    }

    /// <summary>
    /// 清除指定提供方的 Azure 客户端及令牌缓存引用。
    /// </summary>
    /// <param name="providerId">提供方标识。</param>
    public void InvalidateProvider(string providerId)
    {
        lock (this._azureClientLock)
        {
            this._azureClients.Remove(providerId);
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

        string? apiKey = secretStore.GetSecret(config.Id);

        return config.Type switch
        {
            ModelProviderType.OpenAIChatCompletion => this.CreateOpenAIClient(apiKey, config.BaseUrl, modelId, requireKey: true, useResponses),
            ModelProviderType.OpenAICompatible => this.CreateOpenAIClient(apiKey, config.BaseUrl, modelId, requireKey: false, useResponses: false),
            ModelProviderType.ClaudeMessages => this.CreateClaudeClient(apiKey, config.BaseUrl, modelId),
            ModelProviderType.AzureOpenAI => this.CreateAzureClient(config, apiKey, modelId),
            _ => throw new NotSupportedException($"Unsupported model provider type: {config.Type}."),
        };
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
            string message = config.Type != ModelProviderType.AzureOpenAI ? ex.Message : ex switch
            {
                ArgumentException or InvalidOperationException => ex.Message,
                CredentialUnavailableException => "Azure CLI is unavailable or not signed in. Run az login and retry.",
                AuthenticationFailedException => config.AuthenticationMethod == ModelAuthenticationMethod.AzureCli
                    ? "Azure CLI authentication failed. Check the selected subscription, tenant and signed-in account."
                    : "Entra authentication failed. Check tenant ID, client ID and client secret validity.",
                ClientResultException { Status: 401 } => "Azure OpenAI rejected the credential. Check the selected authentication method.",
                ClientResultException { Status: 403 } => "Azure OpenAI access denied. Check inference permissions and resource network restrictions.",
                ClientResultException { Status: 404 } => "Azure OpenAI endpoint or deployment was not found.",
                _ => "Azure OpenAI connection failed. Check the endpoint, network and deployment availability.",
            };
            return new ModelConnectionTestResult(false, message);
        }
    }

#pragma warning disable OPENAI001
    private IChatClient CreateAzureClient(ModelProviderConfig config, string? secret, string deployment)
    {
        lock (this._azureClientLock)
        {
            if (!this._azureClients.TryGetValue(config.Id, out AzureClientEntry? cached)
                || cached.Config != config || !string.Equals(cached.Secret, secret, StringComparison.Ordinal))
            {
                OpenAIClientOptions options = new()
                {
                    Endpoint = new Uri(new Uri(config.BaseUrl!), "openai/v1/"),
                    Transport = new HttpClientPipelineTransport(httpClientFactory.CreateClient("azure-openai")),
                };
                OpenAIClient azureClient = config.AuthenticationMethod switch
                {
                    ModelAuthenticationMethod.ApiKey => new(
                        new ApiKeyCredential(RequireSecret(secret, "Azure OpenAI API key is required.")), options),
                    ModelAuthenticationMethod.AzureCli => new(
                        new BearerTokenPolicy(CreateAzureCliCredential(config), "https://cognitiveservices.azure.com/.default"), options),
                    ModelAuthenticationMethod.ClientSecret => new(
                        new BearerTokenPolicy(new ClientSecretCredential(config.TenantId, config.ClientId,
                            RequireSecret(secret, "Entra client secret is required.")), "https://cognitiveservices.azure.com/.default"), options),
                    _ => throw new NotSupportedException("Unsupported Azure authentication method."),
                };
                cached = new AzureClientEntry(config, secret, azureClient);
                this._azureClients[config.Id] = cached;
            }

            return cached.Client.GetResponsesClient().AsIChatClient(deployment);
        }
    }
#pragma warning restore OPENAI001

    private static string RequireSecret(string? secret, string message) =>
        string.IsNullOrWhiteSpace(secret) ? throw new InvalidOperationException(message) : secret;

    private static TokenCredential CreateAzureCliCredential(ModelProviderConfig config)
    {
        AzureCliCredential credential = new(new AzureCliCredentialOptions
        {
            Subscription = config.SubscriptionId,
            TenantId = config.SubscriptionId is null ? config.TenantId : null,
        });
        return config.SubscriptionId is not null && config.TenantId is not null
            ? new TenantValidatedCredential(credential, config.TenantId)
            : credential;
    }

    private sealed record AzureClientEntry(ModelProviderConfig Config, string? Secret, OpenAIClient Client);

#pragma warning disable OPENAI001
    private IChatClient CreateOpenAIClient(string? apiKey, string? baseUrl, string modelId, bool requireKey, bool useResponses)
    {
        if (requireKey && string.IsNullOrWhiteSpace(apiKey))
        {
            throw new InvalidOperationException("API key is required for OpenAI Chat Completion provider.");
        }

        string effectiveKey = string.IsNullOrWhiteSpace(apiKey) ? "local-no-key" : apiKey;
        ApiKeyCredential credential = new(effectiveKey);
        OpenAIClientOptions options = new()
        {
            Transport = new HttpClientPipelineTransport(httpClientFactory.CreateClient("openai")),
        };
        if (!string.IsNullOrWhiteSpace(baseUrl))
        {
            options.Endpoint = new Uri(baseUrl.Trim());
        }

        OpenAIClient openAIClient = new(credential, options);
        return useResponses
            ? openAIClient.GetResponsesClient().AsIChatClient(modelId)
            : openAIClient.GetChatClient(modelId).AsIChatClient();
    }
#pragma warning restore OPENAI001

    private OwnedChatClient CreateClaudeClient(string? apiKey, string? baseUrl, string modelId)
    {
        if (string.IsNullOrWhiteSpace(apiKey))
        {
            throw new InvalidOperationException("API key is required for Claude Messages provider.");
        }

        string effectiveBaseUrl = string.IsNullOrWhiteSpace(baseUrl)
            ? DefaultClaudeBaseUrl
            : baseUrl.Trim().TrimEnd('/');
        if (effectiveBaseUrl.EndsWith("/v1/messages", StringComparison.OrdinalIgnoreCase))
        {
            effectiveBaseUrl = effectiveBaseUrl[..^"/v1/messages".Length];
        }
        else if (effectiveBaseUrl.EndsWith("/v1", StringComparison.OrdinalIgnoreCase))
        {
            effectiveBaseUrl = effectiveBaseUrl[..^"/v1".Length];
        }

        HttpClient httpClient = httpClientFactory.CreateClient("claude-messages");
        AnthropicClient? anthropicClient = null;
        try
        {
            anthropicClient = new AnthropicClient
            {
                ApiKey = apiKey,
                BaseUrl = effectiveBaseUrl,
                HttpClient = httpClient,
            };
            IChatClient inner = anthropicClient.AsIChatClient(modelId);
            OwnedChatClient wrapped = new(inner, anthropicClient);
            anthropicClient = null;
            return wrapped;
        }
        finally
        {
            anthropicClient?.Dispose();
        }
    }

    private sealed class OwnedChatClient(IChatClient innerClient, IDisposable owner) : DelegatingChatClient(innerClient)
    {
        protected override void Dispose(bool disposing)
        {
            if (disposing)
            {
                owner.Dispose();
            }

            base.Dispose(disposing);
        }
    }
}
