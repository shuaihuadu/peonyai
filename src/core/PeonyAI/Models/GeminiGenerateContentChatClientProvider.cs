// Copyright (c) ShuaiHua Du. All rights reserved.

using Google.GenAI;
using Google.GenAI.Types;

namespace PeonyAI;

/// <summary>通过官方 SDK 适配 Gemini GenerateContent 协议。</summary>
/// <param name="httpClientFactory">HTTP 客户端工厂。</param>
public sealed class GeminiGenerateContentChatClientProvider(IHttpClientFactory httpClientFactory) : IChatClientProvider
{
    /// <inheritdoc />
    public ModelApiFormat ApiFormat => ModelApiFormat.GeminiGenerateContent;
    /// <inheritdoc />
    public IChatClient CreateClient(ModelConnectionContext connection, string modelId)
    {
        HttpClient? httpClient = connection.CreateHttpClient(httpClientFactory, "model-api");
        Client? client = null;
        try
        {
            HttpClient sdkHttpClient = httpClient;
            client = new Client(enterprise: false, vertexAI: false, apiKey: connection.Authentication.ApiKey,
                httpOptions: new HttpOptions { BaseUrl = connection.Endpoint.AbsoluteUri.TrimEnd('/') },
                clientOptions: new Google.GenAI.Types.ClientOptions { HttpClientFactory = () => sdkHttpClient });
            OwnedChatClient result = new(client.AsIChatClient(modelId), client, httpClient);
            client = null;
            httpClient = null;
            return result;
        }
        finally { client?.Dispose(); httpClient?.Dispose(); }
    }
}
