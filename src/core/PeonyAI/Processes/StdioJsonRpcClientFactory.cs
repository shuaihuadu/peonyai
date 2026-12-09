// Copyright (c) ShuaiHua Du. All rights reserved.

namespace PeonyAI;

/// <summary>
/// <see cref="IStdioJsonRpcClientFactory"/> 的默认实现，基于 <see cref="StdioJsonRpcClient"/> 构造客户端实例。
/// </summary>
public sealed class StdioJsonRpcClientFactory : IStdioJsonRpcClientFactory
{
    /// <summary>
    /// 获取共享的默认工厂实例。
    /// </summary>
    public static StdioJsonRpcClientFactory Shared { get; } = new();

    /// <inheritdoc />
    public IStdioJsonRpcClient Create(
        IInteractiveProcessSession session,
        Action<JsonRpcMessage>? onNotification = null,
        Func<JsonRpcMessage, Task>? onServerRequest = null)
    {
        ArgumentNullException.ThrowIfNull(session);
        return new StdioJsonRpcClient(session, onNotification, onServerRequest);
    }
}
