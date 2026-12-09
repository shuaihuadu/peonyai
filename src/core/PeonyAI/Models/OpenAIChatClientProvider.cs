// Copyright (c) ShuaiHua Du. All rights reserved.

using System.ClientModel.Primitives;

namespace PeonyAI.Models;

/// <summary>
/// 支持 OpenAI 官方接口与 OpenAI 兼容接口的 <see cref="IChatClientProvider"/> 策略实现。
/// </summary>
/// <param name="httpClientFactory">HTTP 客户端工厂。</param>
/// <param name="providerType">提供方类型（OpenAI 官方或兼容接口）。</param>
/// <param name="requireApiKey">是否强制要求配置 API Key。</param>
/// <param name="allowResponsesApi">是否允许切换至 Responses API。</param>
public sealed class OpenAIChatClientProvider(
    IHttpClientFactory httpClientFactory,
    ModelProviderType providerType,
    bool requireApiKey,
    bool allowResponsesApi) : IChatClientProvider
{
    /// <inheritdoc />
    public ModelProviderType ProviderType => providerType;

    /// <inheritdoc />
#pragma warning disable OPENAI001
    public IChatClient CreateClient(ModelProviderConfig config, string? secret, string modelId, bool useResponses)
    {
        ArgumentNullException.ThrowIfNull(config);
        if (requireApiKey && string.IsNullOrWhiteSpace(secret))
        {
            throw new InvalidOperationException("API key is required for OpenAI Chat Completion provider.");
        }

        string effectiveKey = string.IsNullOrWhiteSpace(secret) ? "local-no-key" : secret;
        ApiKeyCredential credential = new(effectiveKey);
        OpenAIClientOptions options = new()
        {
            Transport = new HttpClientPipelineTransport(httpClientFactory.CreateClient("openai")),
        };
        if (!string.IsNullOrWhiteSpace(config.BaseUrl))
        {
            options.Endpoint = new Uri(config.BaseUrl.Trim());
        }

        OpenAIClient openAIClient = new(credential, options);
        return allowResponsesApi && useResponses
            ? openAIClient.GetResponsesClient().AsIChatClient(modelId)
            : openAIClient.GetChatClient(modelId).AsIChatClient();
    }
#pragma warning restore OPENAI001
}
