// Copyright (c) ShuaiHua Du. All rights reserved.

namespace PeonyAI;

/// <summary>通过官方 SDK 适配 OpenAI Responses 协议。</summary>
/// <param name="httpClientFactory">HTTP 客户端工厂。</param>
public sealed class OpenAIResponsesChatClientProvider(IHttpClientFactory httpClientFactory) : IChatClientProvider
{
    /// <inheritdoc />
    public ModelApiFormat ApiFormat => ModelApiFormat.OpenAIResponses;

    /// <inheritdoc />
#pragma warning disable OPENAI001
    public IChatClient CreateClient(ModelConnectionContext connection, string modelId)
    {
        HttpClient? httpClient = connection.CreateHttpClient(httpClientFactory, "model-api");
        try
        {
            OpenAIClient client = new(new TransportAuthenticationPolicy(), new OpenAIClientOptions
            {
                Endpoint = connection.Endpoint,
                Transport = new HttpClientPipelineTransport(httpClient),
            });
            OwnedChatClient result = new(client.GetResponsesClient().AsIChatClient(modelId), httpClient);
            httpClient = null;
            return result;
        }
        finally { httpClient?.Dispose(); }
    }
#pragma warning restore OPENAI001
}
