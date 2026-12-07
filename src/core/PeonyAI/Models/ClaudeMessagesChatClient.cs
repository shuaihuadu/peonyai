// Copyright (c) ShuaiHua Du. All rights reserved.

using System.Net.Http.Headers;
using System.Runtime.CompilerServices;
using System.Text;
using System.Text.Json;
using Microsoft.Extensions.AI;

namespace PeonyAI.Models;

/// <summary>
/// 直连 Anthropic Claude Messages API（/v1/messages）的 <see cref="IChatClient"/> 实现，支持同步与 SSE 流式响应。
/// </summary>
/// <param name="httpClient">用于发送请求的 HTTP 客户端。</param>
/// <param name="endpoint">Messages API 完整端点地址。</param>
/// <param name="apiKey">Anthropic API Key。</param>
/// <param name="modelId">目标 Claude 模型名称。</param>
public sealed class ClaudeMessagesChatClient(
    HttpClient httpClient,
    Uri endpoint,
    string apiKey,
    string modelId) : IChatClient
{
    private const string AnthropicVersion = "2023-06-01";
    private readonly ChatClientMetadata _metadata = new("ClaudeMessages", endpoint, modelId);

    /// <inheritdoc />
    public async Task<ChatResponse> GetResponseAsync(
        IEnumerable<ChatMessage> messages,
        ChatOptions? options = null,
        CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(messages);

        using HttpRequestMessage request = this.BuildRequest(messages, options, stream: false);
        using HttpResponseMessage response = await httpClient.SendAsync(request, cancellationToken).ConfigureAwait(false);
        string body = await response.Content.ReadAsStringAsync(cancellationToken).ConfigureAwait(false);
        if (!response.IsSuccessStatusCode)
        {
            throw new HttpRequestException($"Claude Messages API returned {(int)response.StatusCode}: {body}");
        }

        using JsonDocument doc = JsonDocument.Parse(body);
        StringBuilder textBuilder = new();
        if (doc.RootElement.TryGetProperty("content", out JsonElement contentArray) && contentArray.ValueKind == JsonValueKind.Array)
        {
            foreach (JsonElement block in contentArray.EnumerateArray())
            {
                if (block.TryGetProperty("type", out JsonElement typeProp)
                    && string.Equals(typeProp.GetString(), "text", StringComparison.Ordinal)
                    && block.TryGetProperty("text", out JsonElement textProp))
                {
                    textBuilder.Append(textProp.GetString());
                }
            }
        }

        ChatMessage assistantMessage = new(ChatRole.Assistant, textBuilder.ToString());
        return new ChatResponse(assistantMessage)
        {
            ModelId = options?.ModelId ?? modelId,
        };
    }

    /// <inheritdoc />
    public async IAsyncEnumerable<ChatResponseUpdate> GetStreamingResponseAsync(
        IEnumerable<ChatMessage> messages,
        ChatOptions? options = null,
        [EnumeratorCancellation] CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(messages);

        using HttpRequestMessage request = this.BuildRequest(messages, options, stream: true);
        using HttpResponseMessage response = await httpClient.SendAsync(
            request,
            HttpCompletionOption.ResponseHeadersRead,
            cancellationToken).ConfigureAwait(false);

        if (!response.IsSuccessStatusCode)
        {
            string errorBody = await response.Content.ReadAsStringAsync(cancellationToken).ConfigureAwait(false);
            throw new HttpRequestException($"Claude Messages API returned {(int)response.StatusCode}: {errorBody}");
        }

        await using Stream stream = await response.Content.ReadAsStreamAsync(cancellationToken).ConfigureAwait(false);
        using StreamReader reader = new(stream, Encoding.UTF8);

        string? line;
        while ((line = await reader.ReadLineAsync(cancellationToken).ConfigureAwait(false)) is not null)
        {
            if (!line.StartsWith("data:", StringComparison.Ordinal))
            {
                continue;
            }

            string payload = line[5..].Trim();
            if (string.IsNullOrEmpty(payload) || string.Equals(payload, "[DONE]", StringComparison.Ordinal))
            {
                continue;
            }

            string? deltaText = TryExtractDeltaText(payload);
            if (!string.IsNullOrEmpty(deltaText))
            {
                yield return new ChatResponseUpdate(ChatRole.Assistant, deltaText)
                {
                    ModelId = options?.ModelId ?? modelId,
                };
            }
        }
    }

    /// <inheritdoc />
    public object? GetService(Type serviceType, object? serviceKey = null)
    {
        ArgumentNullException.ThrowIfNull(serviceType);
        if (serviceKey is null && serviceType == typeof(ChatClientMetadata))
        {
            return this._metadata;
        }

        return serviceKey is null && serviceType.IsInstanceOfType(this) ? this : null;
    }

    /// <inheritdoc />
    public void Dispose()
    {
        // HttpClient lifecycle is managed by the caller or IHttpClientFactory.
    }

    private HttpRequestMessage BuildRequest(IEnumerable<ChatMessage> messages, ChatOptions? options, bool stream)
    {
        List<string> systemParts = [];
        List<object> apiMessages = [];

        foreach (ChatMessage message in messages)
        {
            string text = message.Text ?? string.Empty;
            if (message.Role == ChatRole.System)
            {
                if (!string.IsNullOrWhiteSpace(text))
                {
                    systemParts.Add(text);
                }

                continue;
            }

            string role = message.Role == ChatRole.Assistant ? "assistant" : "user";
            apiMessages.Add(new { role, content = text });
        }

        if (apiMessages.Count == 0)
        {
            apiMessages.Add(new { role = "user", content = "Hello" });
        }

        Dictionary<string, object> payload = new()
        {
            ["model"] = options?.ModelId ?? modelId,
            ["max_tokens"] = options?.MaxOutputTokens ?? 4096,
            ["stream"] = stream,
            ["messages"] = apiMessages,
        };

        if (systemParts.Count > 0)
        {
            payload["system"] = string.Join("\n\n", systemParts);
        }

        if (options?.Temperature is float temperature)
        {
            payload["temperature"] = temperature;
        }

        string json = JsonSerializer.Serialize(payload);
        HttpRequestMessage request = new(HttpMethod.Post, endpoint)
        {
            Content = new StringContent(json, Encoding.UTF8, "application/json"),
        };
        request.Headers.Add("x-api-key", apiKey);
        request.Headers.Add("anthropic-version", AnthropicVersion);
        request.Headers.Accept.Add(new MediaTypeWithQualityHeaderValue(stream ? "text/event-stream" : "application/json"));
        return request;
    }

    private static string? TryExtractDeltaText(string payload)
    {
        using JsonDocument doc = JsonDocument.Parse(payload);
        if (!doc.RootElement.TryGetProperty("type", out JsonElement typeElement))
        {
            return null;
        }

        if (!string.Equals(typeElement.GetString(), "content_block_delta", StringComparison.Ordinal))
        {
            return null;
        }

        if (doc.RootElement.TryGetProperty("delta", out JsonElement deltaElement)
            && deltaElement.TryGetProperty("type", out JsonElement deltaType)
            && string.Equals(deltaType.GetString(), "text_delta", StringComparison.Ordinal)
            && deltaElement.TryGetProperty("text", out JsonElement textElement))
        {
            return textElement.GetString();
        }

        return null;
    }
}
