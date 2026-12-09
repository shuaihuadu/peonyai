// Copyright (c) ShuaiHua Du. All rights reserved.

using PeonyAI.Abstractions.Serialization;

namespace PeonyAI.Api.Http;

/// <summary>
/// 提供统一的 Server-Sent Events (SSE) 响应头初始化、事件帧写入与刷新能力，供任务事件流与协议桥接复用。
/// </summary>
public static class SseStreamWriter
{
    /// <summary>
    /// 初始化 SSE 响应头（<c>text/event-stream</c> 与 <c>no-cache</c>）。
    /// </summary>
    /// <param name="response">目标 HTTP 响应。</param>
    public static void PrepareHeaders(HttpResponse response)
    {
        ArgumentNullException.ThrowIfNull(response);
        response.StatusCode = StatusCodes.Status200OK;
        response.Headers.ContentType = "text/event-stream";
        response.Headers.CacheControl = "no-cache";
    }

    /// <summary>
    /// 写入一条带可选序号与原始 JSON 载荷的 SSE 事件帧并立即刷新。
    /// </summary>
    /// <param name="response">目标 HTTP 响应。</param>
    /// <param name="eventName">事件名称。</param>
    /// <param name="rawJsonData">已序列化的 JSON 数据。</param>
    /// <param name="id">可选事件序号。</param>
    /// <param name="cancellationToken">取消令牌。</param>
    /// <returns>异步写入任务。</returns>
    public static async Task WriteRawEventAsync(
        HttpResponse response,
        string eventName,
        string rawJsonData,
        string? id = null,
        CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(response);
        string frame = string.IsNullOrEmpty(id)
            ? $"event: {eventName}\ndata: {rawJsonData}\n\n"
            : $"id: {id}\nevent: {eventName}\ndata: {rawJsonData}\n\n";
        await response.WriteAsync(frame, cancellationToken).ConfigureAwait(false);
        await response.Body.FlushAsync(cancellationToken).ConfigureAwait(false);
    }

    /// <summary>
    /// 将对象序列化为标准 Web JSON 后作为 SSE 事件帧写入并刷新。
    /// </summary>
    /// <param name="response">目标 HTTP 响应。</param>
    /// <param name="eventName">事件名称。</param>
    /// <param name="payload">待序列化的事件载荷对象。</param>
    /// <param name="cancellationToken">取消令牌。</param>
    /// <returns>异步写入任务。</returns>
    public static Task WriteJsonEventAsync(
        HttpResponse response,
        string eventName,
        object payload,
        CancellationToken cancellationToken = default)
    {
        string json = JsonSerializer.Serialize(payload, JsonDefaults.Web);
        return WriteRawEventAsync(response, eventName, json, id: null, cancellationToken);
    }
}
