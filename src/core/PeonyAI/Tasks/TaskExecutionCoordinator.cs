// Copyright (c) ShuaiHua Du. All rights reserved.

using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Logging.Abstractions;

namespace PeonyAI;

/// <summary>
/// 协调智能体任务在后台执行、事件持久化、SSE 实时广播与取消控制。
/// </summary>
/// <param name="tasks">任务仓储。</param>
/// <param name="events">任务事件存储。</param>
/// <param name="logger">记录任务执行故障的运行日志。</param>
/// <param name="environmentResolver">可选的外部运行时环境变量解析器。</param>
public sealed class TaskExecutionCoordinator(
    ITaskRepository tasks,
    ITaskEventStore events,
    ExternalAgentEnvironmentResolver? environmentResolver,
    ILogger<TaskExecutionCoordinator> logger)
{
    private readonly ConcurrentDictionary<Guid, CancellationTokenSource> _runningTasks = new();
    private readonly ConcurrentDictionary<Guid, ConcurrentDictionary<Guid, Channel<TaskEventRecord>>> _subscribers = new();

    /// <summary>
    /// 创建不记录运行日志的任务执行协调器。
    /// </summary>
    /// <param name="tasks">任务仓储。</param>
    /// <param name="events">任务事件存储。</param>
    /// <param name="environmentResolver">外部运行时环境变量解析器；为空时不附加外部凭据。</param>
    public TaskExecutionCoordinator(ITaskRepository tasks, ITaskEventStore events, ExternalAgentEnvironmentResolver? environmentResolver = null)
        : this(tasks, events, environmentResolver, NullLogger<TaskExecutionCoordinator>.Instance)
    {
    }

    /// <summary>
    /// 在后台启动一次智能体执行并流式记录所有事件。
    /// </summary>
    /// <param name="request">任务执行请求。</param>
    /// <param name="adapter">业务层选定的执行实例；为空时记录未注册错误。</param>
    /// <param name="agentId">目标智能体标识。</param>
    public void StartRun(AgentRunRequest request, IAgentAdapter? adapter, string agentId) =>
        _ = this.RunAsync(request, adapter, agentId);

    /// <summary>
    /// 执行任务，记录事件并等待最终状态。
    /// </summary>
    /// <param name="request">任务执行请求。</param>
    /// <param name="adapter">业务层选定的执行实例；为空时记录智能体未注册的错误。</param>
    /// <param name="agentId">目标智能体标识。</param>
    /// <param name="onTextDelta">接收新增文本的回调；为空时不通知调用方。</param>
    /// <param name="cancellationToken">调用方的取消令牌。</param>
    /// <returns>任务最终状态，以及失败或取消的原因；完成时原因为 <see langword="null"/>。</returns>
    /// <remarks>执行取消后仍保存取消事件和最终状态，避免任务历史停留在运行中。</remarks>
    internal Task<(string Status, string? Error)> RunAsync(
        AgentRunRequest request, IAgentAdapter? adapter, string agentId,
        Action<string>? onTextDelta = null, CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(request);
        ArgumentException.ThrowIfNullOrWhiteSpace(agentId);

        CancellationTokenSource cts = CancellationTokenSource.CreateLinkedTokenSource(cancellationToken);
        CancellationToken executionToken = cts.Token;
        while (!this._runningTasks.TryAdd(request.TaskId, cts))
        {
            this.Cancel(request.TaskId);
        }

        return Task.Run(() => this.ExecuteCoreAsync(request, adapter, agentId, cts, executionToken, onTextDelta), CancellationToken.None);
    }

    /// <summary>
    /// 取消正在运行中的指定任务。
    /// </summary>
    /// <param name="taskId">任务标识。</param>
    /// <returns>如果找到运行中的任务并触发取消，返回 <see langword="true"/>。</returns>
    public bool Cancel(Guid taskId)
    {
        if (!this._runningTasks.TryRemove(taskId, out CancellationTokenSource? cts))
        {
            return false;
        }

        using (cts)
        {
            cts.Cancel();
        }

        return true;
    }

    /// <summary>
    /// 订阅指定任务的事件流，先回放持久化历史事件，再持续推送实时事件。
    /// </summary>
    /// <param name="taskId">任务标识。</param>
    /// <param name="afterSeq">已消费的最后事件序号（用于断线续传）。</param>
    /// <param name="cancellationToken">取消令牌。</param>
    /// <returns>任务事件异步流。</returns>
    public async IAsyncEnumerable<TaskEventRecord> SubscribeAsync(
        Guid taskId,
        long afterSeq,
        [EnumeratorCancellation] CancellationToken cancellationToken = default)
    {
        Guid subscriptionId = Guid.NewGuid();
        Channel<TaskEventRecord> channel = Channel.CreateUnbounded<TaskEventRecord>();
        ConcurrentDictionary<Guid, Channel<TaskEventRecord>> taskSubscribers =
            this._subscribers.GetOrAdd(taskId, static _ => new ConcurrentDictionary<Guid, Channel<TaskEventRecord>>());
        taskSubscribers[subscriptionId] = channel;

        try
        {
            long lastSentSeq = afterSeq;
            IReadOnlyList<TaskEventRecord> history = await events.ListTaskEventsAsync(taskId, afterSeq, cancellationToken).ConfigureAwait(false);
            foreach (TaskEventRecord item in history)
            {
                lastSentSeq = item.Seq;
                yield return item;
            }

            await foreach (TaskEventRecord liveItem in channel.Reader.ReadAllAsync(cancellationToken).ConfigureAwait(false))
            {
                if (liveItem.Seq <= lastSentSeq)
                {
                    continue;
                }

                lastSentSeq = liveItem.Seq;
                yield return liveItem;
            }
        }
        finally
        {
            taskSubscribers.TryRemove(subscriptionId, out _);
            channel.Writer.TryComplete();
        }
    }

    private async Task<(string Status, string? Error)> ExecuteCoreAsync(
        AgentRunRequest request, IAgentAdapter? adapter, string agentId, CancellationTokenSource cts,
        CancellationToken executionToken, Action<string>? onTextDelta)
    {
        try
        {
            string userMessage = JsonSerializer.Serialize(new
            {
                content = request.Prompt,
                contextFiles = request.ContextFiles,
            }, JsonDefaults.Web);
            await this.PublishEventAsync(request.TaskId, "UserMessageEvent", userMessage, CancellationToken.None).ConfigureAwait(false);
            if (adapter is null)
            {
                string error = $"Agent '{agentId}' is not registered.";
                await this.PublishEventAsync(request.TaskId, new RunFailedEvent("agent_not_found", error), CancellationToken.None).ConfigureAwait(false);
                await tasks.UpdateTaskStateAsync(request.TaskId, "failed", null, CancellationToken.None).ConfigureAwait(false);
                logger.LogWarning("Task {TaskId} could not start because agent {AgentId} is not registered.", request.TaskId, agentId);
                return ("failed", error);
            }

            await tasks.UpdateTaskStateAsync(request.TaskId, "running", null, CancellationToken.None).ConfigureAwait(false);

            AgentRunRequest effectiveRequest = request;
            if (environmentResolver is not null)
            {
                IReadOnlyDictionary<string, string>? envVars = await environmentResolver
                    .ResolveAsync(adapter.Descriptor.Id, request, executionToken)
                    .ConfigureAwait(false);
                if (envVars is not null)
                {
                    effectiveRequest = request with { EnvironmentVariables = envVars };
                }
            }

            string finalStatus = "completed";
            string? runError = null;
            string? boundSessionId = null;
            string? agentFailureReason = null;

            await foreach (AgentRunEvent runEvent in adapter.RunAsync(effectiveRequest, executionToken).ConfigureAwait(false))
            {
                if (runEvent is SessionBoundEvent sessionBound)
                {
                    boundSessionId = sessionBound.ExternalSessionId;
                }
                else if (runEvent is ApprovalRequiredEvent)
                {
                    await tasks.UpdateTaskStateAsync(request.TaskId, "approval", boundSessionId, CancellationToken.None).ConfigureAwait(false);
                }
                else if (runEvent is RunFailedEvent failure)
                {
                    finalStatus = "failed";
                    runError = failure.Message;
                    agentFailureReason = failure.ErrorCode switch
                    {
                        "cancelled" => agentFailureReason ?? "agent_cancelled",
                        "dependency_interrupted" => "dependency_interrupted",
                        "model_client_error" => "model_client_error",
                        "runtime_unavailable" => "runtime_unavailable",
                        _ => "agent_reported_failure",
                    };
                }

                await this.PublishEventAsync(request.TaskId, runEvent, CancellationToken.None).ConfigureAwait(false);
                if (runEvent is TextDeltaEvent delta)
                {
                    onTextDelta?.Invoke(delta.Delta);
                }
            }

            executionToken.ThrowIfCancellationRequested();
            await tasks.UpdateTaskStateAsync(request.TaskId, finalStatus, boundSessionId, CancellationToken.None).ConfigureAwait(false);
            if (agentFailureReason is not null)
            {
                logger.LogWarning("Agent {AgentId} reported a failure for task {TaskId}: {Reason}.", agentId, request.TaskId, agentFailureReason);
            }

            return (finalStatus, runError);
        }
        catch (OperationCanceledException) when (executionToken.IsCancellationRequested)
        {
            const string Error = "Task execution was cancelled.";
            await this.PublishEventAsync(request.TaskId, new RunFailedEvent("cancelled", Error), CancellationToken.None).ConfigureAwait(false);
            await tasks.UpdateTaskStateAsync(request.TaskId, "cancelled", null, CancellationToken.None).ConfigureAwait(false);
            return ("cancelled", Error);
        }
        catch (Exception ex)
        {
            bool dependencyInterrupted = ex is OperationCanceledException;
            string errorCode = dependencyInterrupted ? "dependency_interrupted" : "unexpected_error";
            string error = dependencyInterrupted ? "An agent dependency interrupted the operation." : ex.Message;
            logger.LogError("Agent {AgentId} failed unexpectedly while running task {TaskId}: {ErrorType}.", agentId, request.TaskId, ex.GetType().Name);
            await this.PublishEventAsync(request.TaskId, new RunFailedEvent(errorCode, error), CancellationToken.None).ConfigureAwait(false);
            await tasks.UpdateTaskStateAsync(request.TaskId, "failed", null, CancellationToken.None).ConfigureAwait(false);
            return ("failed", error);
        }
        finally
        {
            if (this._runningTasks.TryRemove(new KeyValuePair<Guid, CancellationTokenSource>(request.TaskId, cts)))
            {
                cts.Dispose();
            }
        }
    }

    private Task PublishEventAsync(Guid taskId, AgentRunEvent runEvent, CancellationToken cancellationToken)
    {
        string payload = JsonSerializer.Serialize(runEvent, JsonDefaults.Web);
        string eventType = runEvent.GetType().Name;
        return this.PublishEventAsync(taskId, eventType, payload, cancellationToken);
    }

    private async Task PublishEventAsync(Guid taskId, string eventType, string payload, CancellationToken cancellationToken)
    {
        TaskEventRecord record = await events.AppendTaskEventAsync(taskId, eventType, payload, cancellationToken).ConfigureAwait(false);

        if (this._subscribers.TryGetValue(taskId, out ConcurrentDictionary<Guid, Channel<TaskEventRecord>>? taskSubscribers))
        {
            foreach (Channel<TaskEventRecord> channel in taskSubscribers.Values)
            {
                channel.Writer.TryWrite(record);
            }
        }
    }
}
