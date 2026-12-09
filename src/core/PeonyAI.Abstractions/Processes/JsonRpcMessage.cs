// Copyright (c) ShuaiHua Du. All rights reserved.

using System.Text.Json;

namespace PeonyAI.Abstractions.Processes;

/// <summary>
/// 表示一条已解析的 JSON-RPC 2.0 消息（响应、服务端反向请求或通知），兼容数字与字符串类型的请求标识。
/// </summary>
/// <param name="IdKey">获取规范化后的请求标识字符串（用于关联挂起请求）；通知消息为 <see langword="null"/>。</param>
/// <param name="RawId">获取原始 JSON 标识元素（用于向对端原样回写响应 ID）。</param>
/// <param name="Method">获取方法名称（请求或通知）；响应消息为 <see langword="null"/>。</param>
/// <param name="Params">获取请求或通知参数 JSON 元素。</param>
/// <param name="Result">获取成功响应结果 JSON 元素。</param>
/// <param name="Error">获取错误响应对象 JSON 元素。</param>
/// <param name="RawLine">获取原始 NDJSON 文本行。</param>
public sealed record JsonRpcMessage(
    string? IdKey,
    JsonElement? RawId,
    string? Method,
    JsonElement? Params,
    JsonElement? Result,
    JsonElement? Error,
    string RawLine)
{
    /// <summary>
    /// 获取当前消息是否为响应帧（携带 ID 且不含 Method）。
    /// </summary>
    public bool IsResponse => this.IdKey is not null && string.IsNullOrEmpty(this.Method);

    /// <summary>
    /// 获取当前消息是否为服务端发起的反向请求（同时携带 ID 与 Method）。
    /// </summary>
    public bool IsServerRequest => this.IdKey is not null && !string.IsNullOrEmpty(this.Method);

    /// <summary>
    /// 获取当前消息是否为单向通知（不含 ID 但携带 Method）。
    /// </summary>
    public bool IsNotification => this.IdKey is null && !string.IsNullOrEmpty(this.Method);

    /// <summary>
    /// 将单行 NDJSON 文本解析为 <see cref="JsonRpcMessage"/>；非 JSON 行返回 <see langword="null"/>。
    /// </summary>
    /// <param name="line">原始标准输出行。</param>
    /// <returns>解析结果或 <see langword="null"/>。</returns>
    public static JsonRpcMessage? TryParse(string line)
    {
        if (string.IsNullOrWhiteSpace(line) || !line.TrimStart().StartsWith('{'))
        {
            return null;
        }

        try
        {
            using JsonDocument doc = JsonDocument.Parse(line);
            JsonElement root = doc.RootElement;
            if (root.ValueKind != JsonValueKind.Object)
            {
                return null;
            }

            string? idKey = null;
            JsonElement? rawId = null;
            if (root.TryGetProperty("id", out JsonElement idProp)
                && idProp.ValueKind is JsonValueKind.Number or JsonValueKind.String)
            {
                rawId = idProp.Clone();
                idKey = NormalizeIdKey(idProp);
            }

            string? method = root.TryGetProperty("method", out JsonElement methodProp) && methodProp.ValueKind == JsonValueKind.String
                ? methodProp.GetString()
                : null;
            JsonElement? @params = root.TryGetProperty("params", out JsonElement paramsProp) ? paramsProp.Clone() : null;
            JsonElement? result = root.TryGetProperty("result", out JsonElement resultProp) ? resultProp.Clone() : null;
            JsonElement? error = root.TryGetProperty("error", out JsonElement errorProp) ? errorProp.Clone() : null;

            return new JsonRpcMessage(idKey, rawId, method, @params, result, error, line);
        }
        catch (JsonException)
        {
            return null;
        }
    }

    /// <summary>
    /// 将数字或字符串 JSON-RPC ID 规范化为唯一查找键。
    /// </summary>
    /// <param name="idElement">JSON 标识元素。</param>
    /// <returns>规范化后的查找键。</returns>
    public static string NormalizeIdKey(JsonElement idElement)
    {
        return idElement.ValueKind switch
        {
            JsonValueKind.Number => $"n:{idElement.GetRawText()}",
            JsonValueKind.String => $"s:{idElement.GetString()}",
            _ => idElement.GetRawText(),
        };
    }

    /// <summary>
    /// 为本地自增数值请求 ID 生成规范化查找键。
    /// </summary>
    /// <param name="numericId">自增数值 ID。</param>
    /// <returns>规范化查找键。</returns>
    public static string FormatNumericIdKey(long numericId)
    {
        return $"n:{numericId.ToString(System.Globalization.CultureInfo.InvariantCulture)}";
    }
}
