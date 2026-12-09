// Copyright (c) ShuaiHua Du. All rights reserved.

using Azure.Core;
using Azure.Identity;
using System.ClientModel.Primitives;

namespace PeonyAI.Models;

/// <summary>
/// 支持 API Key、Azure CLI 与 Entra Client Secret 认证及客户端缓存的 Azure OpenAI <see cref="IChatClientProvider"/> 策略实现。
/// </summary>
/// <param name="httpClientFactory">HTTP 客户端工厂。</param>
public sealed class AzureOpenAIChatClientProvider(IHttpClientFactory httpClientFactory) : IChatClientProvider
{
    private readonly Dictionary<string, AzureClientEntry> _azureClients = new(StringComparer.OrdinalIgnoreCase);
    private readonly object _azureClientLock = new();

    /// <inheritdoc />
    public ModelProviderType ProviderType => ModelProviderType.AzureOpenAI;

    /// <inheritdoc />
#pragma warning disable OPENAI001
    public IChatClient CreateClient(ModelProviderConfig config, string? secret, string modelId, bool useResponses)
    {
        ArgumentNullException.ThrowIfNull(config);
        lock (this._azureClientLock)
        {
            if (!this._azureClients.TryGetValue(config.Id, out AzureClientEntry? cached)
                || cached.Config != config
                || !string.Equals(cached.Secret, secret, StringComparison.Ordinal))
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
                        new BearerTokenPolicy(
                            new ClientSecretCredential(
                                config.TenantId,
                                config.ClientId,
                                RequireSecret(secret, "Entra client secret is required.")),
                            "https://cognitiveservices.azure.com/.default"),
                        options),
                    _ => throw new NotSupportedException("Unsupported Azure authentication method."),
                };
                cached = new AzureClientEntry(config, secret, azureClient);
                this._azureClients[config.Id] = cached;
            }

            return cached.Client.GetResponsesClient().AsIChatClient(modelId);
        }
    }
#pragma warning restore OPENAI001

    /// <inheritdoc />
    public void Invalidate(string providerId)
    {
        lock (this._azureClientLock)
        {
            this._azureClients.Remove(providerId);
        }
    }

    /// <inheritdoc />
    public string MapConnectionError(ModelProviderConfig config, Exception exception)
    {
        ArgumentNullException.ThrowIfNull(config);
        ArgumentNullException.ThrowIfNull(exception);

        return exception switch
        {
            ArgumentException or InvalidOperationException => exception.Message,
            CredentialUnavailableException => "Azure CLI is unavailable or not signed in. Run az login and retry.",
            AuthenticationFailedException => config.AuthenticationMethod == ModelAuthenticationMethod.AzureCli
                ? "Azure CLI authentication failed. Check the selected subscription, tenant and signed-in account."
                : "Entra authentication failed. Check tenant ID, client ID and client secret validity.",
            ClientResultException { Status: 401 } => "Azure OpenAI rejected the credential. Check the selected authentication method.",
            ClientResultException { Status: 403 } => "Azure OpenAI access denied. Check inference permissions and resource network restrictions.",
            ClientResultException { Status: 404 } => "Azure OpenAI endpoint or deployment was not found.",
            _ => "Azure OpenAI connection failed. Check the endpoint, network and deployment availability.",
        };
    }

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
}
