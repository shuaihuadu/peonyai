// Copyright (c) ShuaiHua Du. All rights reserved.

using System.Text.Json;
using PeonyAI.Abstractions.Serialization;

namespace PeonyAI.Abstractions.Processes;

/// <summary>
/// 基于 <see cref="InteractiveProcessSession"/> 的通用 Stdio 行分隔 JSON-RPC 2.0 双向通信客户端，
/// 统一处理请求/响应 ID 关联（兼容数值与字符串 ID）、通知分发、服务端反向请求和优雅回收。
/// </summary>
/// <param name="session">底层交互式子进程会话。</param>
/// <param name="onNotification">收到服务端单向通知时的回调。</param>
/// <param name="onServerRequest">收到服务端反向请求时的异步处理回调。</param>
public sealed class StdioJsonRpcClient(
    InteractiveProcessSession session,
    Action<JsonRpcMessage>? onNotification = null,
    Func<JsonRpcMessage, Task>? onServerRequest = null) : IAsyncDisposable
{
    private readonly SemaphoreSlim _writeLock = new(1, 1);
    private readonly ConcurrentDictionary<string, TaskCompletionSource<JsonRpcMessage>> _pendingRequests = new(StringComparer.Ordinal);
    private readonly List<Task> _backgroundHandlers = [];
    private readonly object _handlersLock = new();
    private long _nextRequestId;
    private Task? _readerTask;
    private bool _disposed;

    /// <summary>
    /// 获取底层交互式子进程会话。
    /// </summary>
    public InteractiveProcessSession Session => session;

    /// <summary>
    /// 启动后台标准输出读取循环。
    /// </summary>
    /// <param name="cancellationToken">取消令牌。</param>
    public void StartReading(CancellationToken cancellationToken = default)
    {
        if (this._readerTask is not null)
        {
            return;
        }

        this._readerTask = Task.Run(() => this.ReadLoopAsync(cancellationToken), CancellationToken.None);
    }

    /// <summary>
    /// 发送 JSON-RPC 2.0 请求并等待对端返回匹配 ID 的响应帧。
    /// </summary>
    /// <param name="method">目标方法名。</param>
    /// <param name="parameters">请求参数对象。</param>
    /// <param name="cancellationToken">取消令牌。</param>
    /// <returns>匹配的响应消息。</returns>
    public async Task<JsonRpcMessage> SendRequestAsync(
        string method,
        object? parameters,
        CancellationToken cancellationToken = default)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(method);
        long id = Interlocked.Increment(ref this._nextRequestId);
        string idKey = JsonRpcMessage.FormatNumericIdKey(id);
        TaskCompletionSource<JsonRpcMessage> tcs = new(TaskCreationOptions.RunContinuationsAsynchronously);
        this._pendingRequests[idKey] = tcs;

        try
        {
            await this.WriteFrameAsync(
                new
                {
                    jsonrpc = "2.0",
                    id,
                    method,
                    @params = parameters,
                },
                cancellationToken).ConfigureAwait(false);

            using CancellationTokenRegistration cancelReg = cancellationToken.Register(() => tcs.TrySetCanceled(cancellationToken));
            return await tcs.Task.ConfigureAwait(false);
        }
        finally
        {
            this._pendingRequests.TryRemove(idKey, out _);
        }
    }

    /// <summary>
    /// 发送单向 JSON-RPC 2.0 通知（无 ID、不等待响应）。
    /// </summary>
    /// <param name="method">通知方法名。</param>
    /// <param name="parameters">通知参数对象。</param>
    /// <param name="cancellationToken">取消令牌。</param>
    /// <returns>异步发送任务。</returns>
    public Task SendNotificationAsync(string method, object? parameters, CancellationToken cancellationToken = default)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(method);
        return this.WriteFrameAsync(
            new
            {
                jsonrpc = "2.0",
                method,
                @params = parameters,
            },
            cancellationToken);
    }

    /// <summary>
    /// 向服务端反向请求回写成功响应（原样保留对端 ID 类型）。
    /// </summary>
    /// <param name="rawId">对端请求中的原始 ID JSON 元素。</param>
    /// <param name="result">响应结果对象。</param>
    /// <param name="cancellationToken">取消令牌。</param>
    /// <returns>异步发送任务。</returns>
    public Task SendResponseAsync(JsonElement rawId, object? result, CancellationToken cancellationToken = default)
    {
        return this.WriteFrameAsync(
            new
            {
                jsonrpc = "2.0",
                id = rawId,
                result,
            },
            cancellationToken);
    }

    /// <summary>
    /// 向服务端反向请求回写标准 JSON-RPC 错误响应。
    /// </summary>
    /// <param name="rawId">对端请求中的原始 ID JSON 元素。</param>
    /// <param name="code">错误码。</param>
    /// <param name="message">错误描述。</param>
    /// <param name="cancellationToken">取消令牌。</param>
    /// <returns>异步发送任务。</returns>
    public Task SendErrorResponseAsync(JsonElement rawId, int code, string message, CancellationToken cancellationToken = default)
    {
        return this.WriteFrameAsync(
            new
            {
                jsonrpc = "2.0",
                id = rawId,
                error = new { code, message },
            },
            cancellationToken);
    }

    /// <summary>
    /// 等待读取循环结束（进程关闭或取消）。
    /// </summary>
    /// <returns>读取任务。</returns>
    public Task WaitForReaderCompletionAsync()
    {
        return this._readerTask ?? Task.CompletedTask;
    }

    /// <inheritdoc />
    public async ValueTask DisposeAsync()
    {
        if (this._disposed)
        {
            return;
        }

        this._disposed = true;
        this.FailAllPending(new ObjectDisposedException(nameof(StdioJsonRpcClient)));
        await session.DisposeAsync().ConfigureAwait(false);

        if (this._readerTask is not null)
        {
            try
            {
                await this._readerTask.ConfigureAwait(false);
            }
            catch (Exception)
            {
                // Ignore reader errors during disposal.
            }
        }

        Task[] handlers;
        lock (this._handlersLock)
        {
            handlers = [.. this._backgroundHandlers];
            this._backgroundHandlers.Clear();
        }

        if (handlers.Length > 0)
        {
            try
            {
                await Task.WhenAll(handlers).ConfigureAwait(false);
            }
            catch (Exception)
            {
                // Ignore background handler failures during disposal.
            }
        }

        this._writeLock.Dispose();
    }

    private async Task WriteFrameAsync(object payload, CancellationToken cancellationToken)
    {
        string json = JsonSerializer.Serialize(payload, JsonDefaults.Web);
        await this._writeLock.WaitAsync(cancellationToken).ConfigureAwait(false);
        try
        {
            await session.StandardInput.WriteLineAsync(json.AsMemory(), cancellationToken).ConfigureAwait(false);
            await session.StandardInput.FlushAsync(cancellationToken).ConfigureAwait(false);
        }
        finally
        {
            this._writeLock.Release();
        }
    }

    private async Task ReadLoopAsync(CancellationToken cancellationToken)
    {
        try
        {
            string? line;
            while ((line = await session.StandardOutput.ReadLineAsync(cancellationToken).ConfigureAwait(false)) is not null)
            {
                JsonRpcMessage? message = JsonRpcMessage.TryParse(line);
                if (message is null)
                {
                    continue;
                }

                if (message.IsResponse && message.IdKey is not null)
                {
                    if (this._pendingRequests.TryRemove(message.IdKey, out TaskCompletionSource<JsonRpcMessage>? tcs))
                    {
                        tcs.TrySetResult(message);
                    }

                    continue;
                }

                if (message.IsServerRequest && onServerRequest is not null)
                {
                    Task handlerTask = Task.Run(() => onServerRequest(message), CancellationToken.None);
                    lock (this._handlersLock)
                    {
                        this._backgroundHandlers.Add(handlerTask);
                    }

                    continue;
                }

                if (message.IsNotification)
                {
                    onNotification?.Invoke(message);
                }
            }
        }
        catch (OperationCanceledException)
        {
            // Normal cancellation.
        }
        catch (Exception ex)
        {
            this.FailAllPending(ex);
        }
        finally
        {
            string stderr = session.GetStandardErrorSnapshot();
            string reason = string.IsNullOrWhiteSpace(stderr)
                ? "JSON-RPC process closed before responding."
                : $"JSON-RPC process closed: {stderr}";
            this.FailAllPending(new IOException(reason));
        }
    }

    private void FailAllPending(Exception exception)
    {
        foreach (string key in this._pendingRequests.Keys)
        {
            if (this._pendingRequests.TryRemove(key, out TaskCompletionSource<JsonRpcMessage>? tcs))
            {
                tcs.TrySetException(exception);
            }
        }
    }
}
