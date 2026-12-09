// Copyright (c) ShuaiHua Du. All rights reserved.

using System.Text.Json;

namespace PeonyAI;

/// <summary>
/// 基于 Stdio 的行分隔 JSON-RPC 2.0 双向通信客户端契约。
/// </summary>
public interface IStdioJsonRpcClient : IAsyncDisposable
{
    /// <summary>
    /// 获取底层交互式子进程会话。
    /// </summary>
    IInteractiveProcessSession Session { get; }

    /// <summary>
    /// 启动后台标准输出读取循环。
    /// </summary>
    /// <param name="cancellationToken">取消令牌。</param>
    void StartReading(CancellationToken cancellationToken = default);

    /// <summary>
    /// 发送 JSON-RPC 2.0 请求并等待对端返回匹配 ID 的响应帧。
    /// </summary>
    /// <param name="method">目标方法名。</param>
    /// <param name="parameters">请求参数对象。</param>
    /// <param name="cancellationToken">取消令牌。</param>
    /// <returns>匹配的响应消息。</returns>
    Task<JsonRpcMessage> SendRequestAsync(
        string method,
        object? parameters,
        CancellationToken cancellationToken = default);

    /// <summary>
    /// 发送单向 JSON-RPC 2.0 通知（无 ID、不等待响应）。
    /// </summary>
    /// <param name="method">通知方法名。</param>
    /// <param name="parameters">通知参数对象。</param>
    /// <param name="cancellationToken">取消令牌。</param>
    /// <returns>异步发送任务。</returns>
    Task SendNotificationAsync(
        string method,
        object? parameters,
        CancellationToken cancellationToken = default);

    /// <summary>
    /// 向服务端反向请求回写成功响应（原样保留对端 ID 类型）。
    /// </summary>
    /// <param name="rawId">对端请求中的原始 ID JSON 元素。</param>
    /// <param name="result">响应结果对象。</param>
    /// <param name="cancellationToken">取消令牌。</param>
    /// <returns>异步发送任务。</returns>
    Task SendResponseAsync(
        JsonElement rawId,
        object? result,
        CancellationToken cancellationToken = default);

    /// <summary>
    /// 向服务端反向请求回写标准 JSON-RPC 错误响应。
    /// </summary>
    /// <param name="rawId">对端请求中的原始 ID JSON 元素。</param>
    /// <param name="code">错误码。</param>
    /// <param name="message">错误描述。</param>
    /// <param name="cancellationToken">取消令牌。</param>
    /// <returns>异步发送任务。</returns>
    Task SendErrorResponseAsync(
        JsonElement rawId,
        int code,
        string message,
        CancellationToken cancellationToken = default);

    /// <summary>
    /// 等待读取循环结束（进程关闭或取消）。
    /// </summary>
    /// <returns>读取任务。</returns>
    Task WaitForReaderCompletionAsync();
}
