// Copyright (c) ShuaiHua Du. All rights reserved.

namespace PeonyAI;

/// <summary>
/// 支持 OpenAI 官方接口与 OpenAI 兼容接口的 <see cref="IChatClientProvider"/> 策略实现。
/// </summary>
/// <param name="httpClientFactory">HTTP 客户端工厂。</param>
public sealed class OpenAIChatClientProvider(IHttpClientFactory httpClientFactory) : IChatClientProvider
{
    /// <inheritdoc />
    public ModelApiFormat ApiFormat => ModelApiFormat.OpenAIChatCompletions;

    /// <inheritdoc />
#pragma warning disable OPENAI001
    public IChatClient CreateClient(ModelConnectionContext connection, string modelId)
    {
        HttpClient? httpClient = connection.CreateHttpClient(httpClientFactory, "model-api");
        try
        {
            OpenAIClientOptions options = new()
            {
                Endpoint = connection.Endpoint,
                Transport = new HttpClientPipelineTransport(httpClient),
            };
            OpenAIClient openAIClient = new(new TransportAuthenticationPolicy(), options);
            OwnedChatClient result = new(openAIClient.GetChatClient(modelId).AsIChatClient(), httpClient);
            httpClient = null;
            return result;
        }
        finally { httpClient?.Dispose(); }
    }
#pragma warning restore OPENAI001
}
