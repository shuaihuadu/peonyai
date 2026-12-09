// Copyright (c) ShuaiHua Du. All rights reserved.

namespace PeonyAI;

/// <summary>
/// 用于基于交互式子进程会话创建 <see cref="IStdioJsonRpcClient"/> 实例的工厂契约。
/// </summary>
public interface IStdioJsonRpcClientFactory
{
    /// <summary>
    /// 创建绑定到指定交互式子进程会话的 Stdio JSON-RPC 2.0 客户端。
    /// </summary>
    /// <param name="session">底层交互式子进程会话。</param>
    /// <param name="onNotification">收到服务端单向通知时的回调。</param>
    /// <param name="onServerRequest">收到服务端反向请求时的异步处理回调。</param>
    /// <returns>创建好的 JSON-RPC 客户端。</returns>
    IStdioJsonRpcClient Create(
        IInteractiveProcessSession session,
        Action<JsonRpcMessage>? onNotification = null,
        Func<JsonRpcMessage, Task>? onServerRequest = null);
}
