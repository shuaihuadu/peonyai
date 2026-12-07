// Copyright (c) ShuaiHua Du. All rights reserved.

using System.Text;
using System.Text.Json;
using Microsoft.Extensions.AI;
using PeonyAI.Abstractions.Models;
using PeonyAI.Storage;

namespace PeonyAI.Models;

/// <summary>
/// 本地 Anthropic Messages 协议兼容桥接器：将 Claude Code 发出的 <c>/v1/messages</c> 请求（含工具调用与 SSE 流式响应）
/// 转换为统一的 <see cref="IChatClient"/> 调用，从而支持通过 OpenAI 或任意 OpenAI 兼容接口驱动 Claude Code。
/// </summary>
/// <param name="store">本地 SQLite 存储。</param>
/// <param name="chatClientFactory">统一对话客户端工厂。</param>
public sealed class AnthropicMessagesBridge(
    PeonySqliteStore store,
    ChatClientFactory chatClientFactory)
{
    private static readonly JsonSerializerOptions serializerOptions = new(JsonSerializerDefaults.Web);

    /// <summary>
    /// 处理兼容 Anthropic Messages 协议的对话请求（支持流式 SSE 与非流式 JSON）。
    /// </summary>
    /// <param name="providerId">目标模型提供方标识。</param>
    /// <param name="httpContext">当前 HTTP 上下文。</param>
    /// <param name="cancellationToken">取消令牌。</param>
    /// <returns>异步任务。</returns>
    public async Task HandleMessagesAsync(
        string providerId,
        HttpContext httpContext,
        CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(httpContext);

        IReadOnlyList<ModelProviderConfig> providers = await store.ListModelProvidersAsync(cancellationToken).ConfigureAwait(false);
        ModelProviderConfig? provider = providers.FirstOrDefault(p =>
            string.Equals(p.Id, providerId, StringComparison.OrdinalIgnoreCase));
        if (provider is null)
        {
            await WriteAnthropicErrorAsync(
                httpContext,
                StatusCodes.Status404NotFound,
                "not_found_error",
                $"Model provider '{providerId}' was not found.",
                cancellationToken).ConfigureAwait(false);
            return;
        }

        JsonDocument requestDoc;
        try
        {
            requestDoc = await JsonDocument.ParseAsync(httpContext.Request.Body, cancellationToken: cancellationToken).ConfigureAwait(false);
        }
        catch (JsonException ex)
        {
            await WriteAnthropicErrorAsync(
                httpContext,
                StatusCodes.Status400BadRequest,
                "invalid_request_error",
                $"Invalid JSON body: {ex.Message}",
                cancellationToken).ConfigureAwait(false);
            return;
        }

        using (requestDoc)
        {
            TranslatedRequest translated = TranslateRequest(requestDoc.RootElement, provider.DefaultModel);
            string effectiveModel = !string.IsNullOrWhiteSpace(translated.RequestedModel)
                ? translated.RequestedModel
                : provider.DefaultModel;

            try
            {
                using IChatClient chatClient = chatClientFactory.CreateClient(provider, effectiveModel);
                if (translated.Stream)
                {
                    await WriteStreamingResponseAsync(httpContext, chatClient, translated, effectiveModel, cancellationToken).ConfigureAwait(false);
                }
                else
                {
                    await WriteNonStreamingResponseAsync(httpContext, chatClient, translated, effectiveModel, cancellationToken).ConfigureAwait(false);
                }
            }
            catch (OperationCanceledException) when (cancellationToken.IsCancellationRequested)
            {
                // Request cancelled by client.
            }
            catch (Exception ex)
            {
                if (!httpContext.Response.HasStarted)
                {
                    await WriteAnthropicErrorAsync(
                        httpContext,
                        StatusCodes.Status502BadGateway,
                        "api_error",
                        ex.Message,
                        cancellationToken).ConfigureAwait(false);
                }
            }
        }
    }

    /// <summary>
    /// 处理兼容 Anthropic <c>/v1/messages/count_tokens</c> 的估算请求。
    /// </summary>
    /// <param name="httpContext">当前 HTTP 上下文。</param>
    /// <param name="cancellationToken">取消令牌。</param>
    /// <returns>异步任务。</returns>
    public static async Task HandleCountTokensAsync(HttpContext httpContext, CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(httpContext);
        using StreamReader reader = new(httpContext.Request.Body, Encoding.UTF8);
        string body = await reader.ReadToEndAsync(cancellationToken).ConfigureAwait(false);
        int estimatedTokens = Math.Max(1, body.Length / 4);
        httpContext.Response.StatusCode = StatusCodes.Status200OK;
        await httpContext.Response.WriteAsJsonAsync(new { input_tokens = estimatedTokens }, serializerOptions, cancellationToken).ConfigureAwait(false);
    }

    /// <summary>
    /// 将 Anthropic Messages JSON 请求转换为统一的 <see cref="ChatMessage"/> 列表与 <see cref="ChatOptions"/>。
    /// </summary>
    /// <param name="root">Anthropic 请求根 JSON 元素。</param>
    /// <param name="defaultModel">提供方默认模型名称。</param>
    /// <returns>转换结果。</returns>
    public static TranslatedRequest TranslateRequest(JsonElement root, string defaultModel)
    {
        List<ChatMessage> messages = [];

        if (root.TryGetProperty("system", out JsonElement systemProp))
        {
            string? systemText = ExtractSystemPrompt(systemProp);
            if (!string.IsNullOrWhiteSpace(systemText))
            {
                messages.Add(new ChatMessage(ChatRole.System, systemText));
            }
        }

        if (root.TryGetProperty("messages", out JsonElement messagesProp) && messagesProp.ValueKind == JsonValueKind.Array)
        {
            foreach (JsonElement item in messagesProp.EnumerateArray())
            {
                AppendTranslatedMessage(item, messages);
            }
        }

        string requestedModel = root.TryGetProperty("model", out JsonElement modelProp) && modelProp.ValueKind == JsonValueKind.String
            ? modelProp.GetString() ?? defaultModel
            : defaultModel;
        bool stream = root.TryGetProperty("stream", out JsonElement streamProp) && streamProp.ValueKind == JsonValueKind.True;

        ChatOptions options = new()
        {
            ModelId = requestedModel,
        };

        if (root.TryGetProperty("max_tokens", out JsonElement maxTokensProp) && maxTokensProp.TryGetInt32(out int maxTokens))
        {
            options.MaxOutputTokens = maxTokens;
        }

        if (root.TryGetProperty("temperature", out JsonElement tempProp) && tempProp.TryGetSingle(out float temperature))
        {
            options.Temperature = temperature;
        }

        if (root.TryGetProperty("top_p", out JsonElement topPProp) && topPProp.TryGetSingle(out float topP))
        {
            options.TopP = topP;
        }

        if (root.TryGetProperty("stop_sequences", out JsonElement stopProp) && stopProp.ValueKind == JsonValueKind.Array)
        {
            List<string> stops = [];
            foreach (JsonElement stop in stopProp.EnumerateArray())
            {
                string? s = stop.GetString();
                if (!string.IsNullOrEmpty(s))
                {
                    stops.Add(s);
                }
            }

            if (stops.Count > 0)
            {
                options.StopSequences = stops;
            }
        }

        if (root.TryGetProperty("tools", out JsonElement toolsProp) && toolsProp.ValueKind == JsonValueKind.Array)
        {
            List<AITool> tools = [];
            foreach (JsonElement toolElement in toolsProp.EnumerateArray())
            {
                string? name = toolElement.TryGetProperty("name", out JsonElement nameProp) ? nameProp.GetString() : null;
                if (string.IsNullOrWhiteSpace(name))
                {
                    continue;
                }

                string description = toolElement.TryGetProperty("description", out JsonElement descProp)
                    ? descProp.GetString() ?? string.Empty
                    : string.Empty;
                JsonElement schema = toolElement.TryGetProperty("input_schema", out JsonElement schemaProp)
                    ? schemaProp.Clone()
                    : JsonDocument.Parse("{\"type\":\"object\",\"properties\":{}}").RootElement.Clone();
                tools.Add(new BridgeToolDeclaration(name, description, schema));
            }

            if (tools.Count > 0)
            {
                options.Tools = tools;
            }
        }

        return new TranslatedRequest(messages, options, requestedModel, stream);
    }

    private static async Task WriteNonStreamingResponseAsync(
        HttpContext httpContext,
        IChatClient chatClient,
        TranslatedRequest translated,
        string modelId,
        CancellationToken cancellationToken)
    {
        ChatResponse response = await chatClient.GetResponseAsync(translated.Messages, translated.Options, cancellationToken).ConfigureAwait(false);
        List<object> contentBlocks = [];
        bool hasToolUse = false;

        foreach (ChatMessage message in response.Messages)
        {
            foreach (AIContent content in message.Contents)
            {
                if (content is TextContent textContent && !string.IsNullOrEmpty(textContent.Text))
                {
                    contentBlocks.Add(new { type = "text", text = textContent.Text });
                }
                else if (content is FunctionCallContent callContent)
                {
                    hasToolUse = true;
                    string callId = string.IsNullOrWhiteSpace(callContent.CallId)
                        ? $"toolu_{Guid.CreateVersion7():N}"
                        : callContent.CallId;
                    contentBlocks.Add(new
                    {
                        type = "tool_use",
                        id = callId,
                        name = callContent.Name,
                        input = callContent.Arguments ?? new Dictionary<string, object?>(),
                    });
                }
            }
        }

        if (contentBlocks.Count == 0 && !string.IsNullOrEmpty(response.Text))
        {
            contentBlocks.Add(new { type = "text", text = response.Text });
        }

        string stopReason = ResolveStopReason(response.FinishReason, hasToolUse);
        long inputTokens = response.Usage?.InputTokenCount ?? 0;
        long outputTokens = response.Usage?.OutputTokenCount ?? 0;

        object payload = new
        {
            id = $"msg_{Guid.CreateVersion7():N}",
            type = "message",
            role = "assistant",
            model = modelId,
            content = contentBlocks,
            stop_reason = stopReason,
            stop_sequence = (string?)null,
            usage = new
            {
                input_tokens = inputTokens,
                output_tokens = outputTokens,
            },
        };

        httpContext.Response.StatusCode = StatusCodes.Status200OK;
        await httpContext.Response.WriteAsJsonAsync(payload, serializerOptions, cancellationToken).ConfigureAwait(false);
    }

    private static async Task WriteStreamingResponseAsync(
        HttpContext httpContext,
        IChatClient chatClient,
        TranslatedRequest translated,
        string modelId,
        CancellationToken cancellationToken)
    {
        httpContext.Response.StatusCode = StatusCodes.Status200OK;
        httpContext.Response.Headers.ContentType = "text/event-stream";
        httpContext.Response.Headers.CacheControl = "no-cache";

        string messageId = $"msg_{Guid.CreateVersion7():N}";
        await WriteSseEventAsync(
            httpContext.Response,
            "message_start",
            new
            {
                type = "message_start",
                message = new
                {
                    id = messageId,
                    type = "message",
                    role = "assistant",
                    model = modelId,
                    content = Array.Empty<object>(),
                    stop_reason = (string?)null,
                    stop_sequence = (string?)null,
                    usage = new
                    {
                        input_tokens = 0,
                        output_tokens = 0,
                    },
                },
            },
            cancellationToken).ConfigureAwait(false);

        int nextBlockIndex = 0;
        int? openTextBlockIndex = null;
        bool hasToolUse = false;
        ChatFinishReason? finishReason = null;
        long inputTokens = 0;
        long outputTokens = 0;

        await foreach (ChatResponseUpdate update in chatClient.GetStreamingResponseAsync(translated.Messages, translated.Options, cancellationToken).ConfigureAwait(false))
        {
            if (update.FinishReason is not null)
            {
                finishReason = update.FinishReason;
            }

            if (!string.IsNullOrEmpty(update.Text))
            {
                if (openTextBlockIndex is null)
                {
                    openTextBlockIndex = nextBlockIndex++;
                    await WriteSseEventAsync(
                        httpContext.Response,
                        "content_block_start",
                        new
                        {
                            type = "content_block_start",
                            index = openTextBlockIndex.Value,
                            content_block = new { type = "text", text = string.Empty },
                        },
                        cancellationToken).ConfigureAwait(false);
                }

                await WriteSseEventAsync(
                    httpContext.Response,
                    "content_block_delta",
                    new
                    {
                        type = "content_block_delta",
                        index = openTextBlockIndex.Value,
                        delta = new { type = "text_delta", text = update.Text },
                    },
                    cancellationToken).ConfigureAwait(false);
            }

            foreach (AIContent content in update.Contents)
            {
                if (content is UsageContent usageContent)
                {
                    inputTokens = usageContent.Details.InputTokenCount ?? inputTokens;
                    outputTokens = usageContent.Details.OutputTokenCount ?? outputTokens;
                }
                else if (content is FunctionCallContent callContent)
                {
                    if (openTextBlockIndex is not null)
                    {
                        await WriteSseEventAsync(
                            httpContext.Response,
                            "content_block_stop",
                            new { type = "content_block_stop", index = openTextBlockIndex.Value },
                            cancellationToken).ConfigureAwait(false);
                        openTextBlockIndex = null;
                    }

                    hasToolUse = true;
                    int toolIndex = nextBlockIndex++;
                    string callId = string.IsNullOrWhiteSpace(callContent.CallId)
                        ? $"toolu_{Guid.CreateVersion7():N}"
                        : callContent.CallId;

                    await WriteSseEventAsync(
                        httpContext.Response,
                        "content_block_start",
                        new
                        {
                            type = "content_block_start",
                            index = toolIndex,
                            content_block = new
                            {
                                type = "tool_use",
                                id = callId,
                                name = callContent.Name,
                                input = new Dictionary<string, object?>(),
                            },
                        },
                        cancellationToken).ConfigureAwait(false);

                    string argsJson = callContent.Arguments is not null
                        ? JsonSerializer.Serialize(callContent.Arguments, serializerOptions)
                        : "{}";
                    await WriteSseEventAsync(
                        httpContext.Response,
                        "content_block_delta",
                        new
                        {
                            type = "content_block_delta",
                            index = toolIndex,
                            delta = new
                            {
                                type = "input_json_delta",
                                partial_json = argsJson,
                            },
                        },
                        cancellationToken).ConfigureAwait(false);

                    await WriteSseEventAsync(
                        httpContext.Response,
                        "content_block_stop",
                        new { type = "content_block_stop", index = toolIndex },
                        cancellationToken).ConfigureAwait(false);
                }
            }
        }

        if (openTextBlockIndex is not null)
        {
            await WriteSseEventAsync(
                httpContext.Response,
                "content_block_stop",
                new { type = "content_block_stop", index = openTextBlockIndex.Value },
                cancellationToken).ConfigureAwait(false);
        }

        string stopReason = ResolveStopReason(finishReason, hasToolUse);
        await WriteSseEventAsync(
            httpContext.Response,
            "message_delta",
            new
            {
                type = "message_delta",
                delta = new
                {
                    stop_reason = stopReason,
                    stop_sequence = (string?)null,
                },
                usage = new
                {
                    input_tokens = inputTokens,
                    output_tokens = outputTokens,
                },
            },
            cancellationToken).ConfigureAwait(false);

        await WriteSseEventAsync(
            httpContext.Response,
            "message_stop",
            new { type = "message_stop" },
            cancellationToken).ConfigureAwait(false);
    }

    private static async Task WriteSseEventAsync(
        HttpResponse response,
        string eventName,
        object payload,
        CancellationToken cancellationToken)
    {
        string json = JsonSerializer.Serialize(payload, serializerOptions);
        string frame = $"event: {eventName}\ndata: {json}\n\n";
        await response.WriteAsync(frame, cancellationToken).ConfigureAwait(false);
        await response.Body.FlushAsync(cancellationToken).ConfigureAwait(false);
    }

    private static async Task WriteAnthropicErrorAsync(
        HttpContext httpContext,
        int statusCode,
        string errorType,
        string message,
        CancellationToken cancellationToken)
    {
        httpContext.Response.StatusCode = statusCode;
        await httpContext.Response.WriteAsJsonAsync(
            new
            {
                type = "error",
                error = new
                {
                    type = errorType,
                    message,
                },
            },
            serializerOptions,
            cancellationToken).ConfigureAwait(false);
    }

    private static string ResolveStopReason(ChatFinishReason? finishReason, bool hasToolUse)
    {
        if (hasToolUse || finishReason == ChatFinishReason.ToolCalls)
        {
            return "tool_use";
        }

        if (finishReason == ChatFinishReason.Length)
        {
            return "max_tokens";
        }

        return "end_turn";
    }

    private static string? ExtractSystemPrompt(JsonElement systemProp)
    {
        if (systemProp.ValueKind == JsonValueKind.String)
        {
            return systemProp.GetString();
        }

        if (systemProp.ValueKind != JsonValueKind.Array)
        {
            return null;
        }

        StringBuilder sb = new();
        foreach (JsonElement block in systemProp.EnumerateArray())
        {
            if (block.ValueKind == JsonValueKind.Object
                && block.TryGetProperty("text", out JsonElement textProp)
                && textProp.ValueKind == JsonValueKind.String)
            {
                if (sb.Length > 0)
                {
                    sb.AppendLine();
                }

                sb.Append(textProp.GetString());
            }
        }

        return sb.Length > 0 ? sb.ToString() : null;
    }

    private static void AppendTranslatedMessage(JsonElement item, List<ChatMessage> target)
    {
        string roleName = item.TryGetProperty("role", out JsonElement roleProp)
            ? roleProp.GetString() ?? "user"
            : "user";
        ChatRole role = string.Equals(roleName, "assistant", StringComparison.OrdinalIgnoreCase)
            ? ChatRole.Assistant
            : ChatRole.User;

        if (!item.TryGetProperty("content", out JsonElement contentProp))
        {
            return;
        }

        if (contentProp.ValueKind == JsonValueKind.String)
        {
            string? text = contentProp.GetString();
            if (!string.IsNullOrEmpty(text))
            {
                target.Add(new ChatMessage(role, text));
            }

            return;
        }

        if (contentProp.ValueKind != JsonValueKind.Array)
        {
            return;
        }

        List<AIContent> toolResults = [];
        List<AIContent> regularContents = [];

        foreach (JsonElement block in contentProp.EnumerateArray())
        {
            string? blockType = block.TryGetProperty("type", out JsonElement typeProp)
                ? typeProp.GetString()
                : null;

            switch (blockType)
            {
                case "text":
                {
                    string? text = block.TryGetProperty("text", out JsonElement textProp) ? textProp.GetString() : null;
                    if (!string.IsNullOrEmpty(text))
                    {
                        regularContents.Add(new TextContent(text));
                    }

                    break;
                }

                case "tool_use":
                {
                    string callId = block.TryGetProperty("id", out JsonElement idProp)
                        ? idProp.GetString() ?? $"toolu_{Guid.CreateVersion7():N}"
                        : $"toolu_{Guid.CreateVersion7():N}";
                    string name = block.TryGetProperty("name", out JsonElement nameProp)
                        ? nameProp.GetString() ?? "tool"
                        : "tool";
                    Dictionary<string, object?>? arguments = block.TryGetProperty("input", out JsonElement inputProp)
                        && inputProp.ValueKind == JsonValueKind.Object
                        ? JsonSerializer.Deserialize<Dictionary<string, object?>>(inputProp.GetRawText(), serializerOptions)
                        : null;
                    regularContents.Add(new FunctionCallContent(callId, name, arguments));
                    break;
                }

                case "tool_result":
                {
                    string callId = block.TryGetProperty("tool_use_id", out JsonElement idProp)
                        ? idProp.GetString() ?? string.Empty
                        : string.Empty;
                    string resultText = ExtractToolResultText(block);
                    toolResults.Add(new FunctionResultContent(callId, resultText));
                    break;
                }
            }
        }

        if (toolResults.Count > 0)
        {
            target.Add(new ChatMessage(ChatRole.Tool, toolResults));
        }

        if (regularContents.Count > 0)
        {
            target.Add(new ChatMessage(role, regularContents));
        }
    }

    private static string ExtractToolResultText(JsonElement block)
    {
        if (!block.TryGetProperty("content", out JsonElement contentProp))
        {
            return string.Empty;
        }

        if (contentProp.ValueKind == JsonValueKind.String)
        {
            return contentProp.GetString() ?? string.Empty;
        }

        if (contentProp.ValueKind == JsonValueKind.Array)
        {
            StringBuilder sb = new();
            foreach (JsonElement part in contentProp.EnumerateArray())
            {
                if (part.ValueKind == JsonValueKind.Object
                    && part.TryGetProperty("text", out JsonElement textProp)
                    && textProp.ValueKind == JsonValueKind.String)
                {
                    if (sb.Length > 0)
                    {
                        sb.AppendLine();
                    }

                    sb.Append(textProp.GetString());
                }
            }

            return sb.ToString();
        }

        return contentProp.GetRawText();
    }

    /// <summary>
    /// 表示转换后的 Anthropic Messages 请求结构。
    /// </summary>
    /// <param name="Messages">转换后的统一对话消息列表。</param>
    /// <param name="Options">转换后的推理选项。</param>
    /// <param name="RequestedModel">请求指定的模型名称。</param>
    /// <param name="Stream">是否启用 SSE 流式响应。</param>
    public sealed record TranslatedRequest(
        IReadOnlyList<ChatMessage> Messages,
        ChatOptions Options,
        string RequestedModel,
        bool Stream);

    private sealed class BridgeToolDeclaration(string name, string description, JsonElement jsonSchema) : AIFunctionDeclaration
    {
        public override string Name => name;

        public override string Description => description;

        public override JsonElement JsonSchema => jsonSchema;
    }
}
