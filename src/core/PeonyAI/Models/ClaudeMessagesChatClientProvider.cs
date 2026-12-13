// Copyright (c) ShuaiHua Du. All rights reserved.

namespace PeonyAI;

/// <summary>
/// 基于官方 Anthropic SDK 的 Claude Messages <see cref="IChatClientProvider"/> 策略实现。
/// </summary>
/// <param name="httpClientFactory">HTTP 客户端工厂。</param>
public sealed class ClaudeMessagesChatClientProvider(IHttpClientFactory httpClientFactory) : IChatClientProvider
{
    private const string DefaultClaudeBaseUrl = "https://api.anthropic.com";

    /// <inheritdoc />
    public ModelApiFormat ApiFormat => ModelApiFormat.AnthropicMessages;

    /// <inheritdoc />
    public IChatClient CreateClient(ModelConnectionContext connection, string modelId)
    {
        HttpClient? httpClient = connection.CreateHttpClient(httpClientFactory, "model-api");
        AnthropicClient? anthropicClient = null;
        try
        {
            anthropicClient = new AnthropicClient
            {
                ApiKey = null,
                BaseUrl = connection.Endpoint.AbsoluteUri.TrimEnd('/'),
                HttpClient = httpClient,
            };
            IChatClient inner = anthropicClient.AsIChatClient(modelId);
            OwnedChatClient wrapped = new(inner, anthropicClient, httpClient);
            anthropicClient = null;
            httpClient = null;
            return wrapped;
        }
        finally
        {
            anthropicClient?.Dispose();
            httpClient?.Dispose();
        }
    }

    /// <summary>
    /// 规范化 Anthropic Base URL，去除尾部的 `/v1/messages` 或 `/v1`。
    /// </summary>
    /// <param name="baseUrl">原始配置地址。</param>
    /// <returns>规范化后的根地址。</returns>
    public static string NormalizeAnthropicBaseUrl(string? baseUrl)
    {
        string effectiveBaseUrl = string.IsNullOrWhiteSpace(baseUrl)
            ? DefaultClaudeBaseUrl
            : baseUrl.Trim().TrimEnd('/');
        if (effectiveBaseUrl.EndsWith("/v1/messages", StringComparison.OrdinalIgnoreCase))
        {
            return effectiveBaseUrl[..^"/v1/messages".Length];
        }

        if (effectiveBaseUrl.EndsWith("/v1", StringComparison.OrdinalIgnoreCase))
        {
            return effectiveBaseUrl[..^"/v1".Length];
        }

        return effectiveBaseUrl;
    }
}
