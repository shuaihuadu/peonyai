// Copyright (c) ShuaiHua Du. All rights reserved.

namespace PeonyAI.Execution;

/// <summary>
/// 协调智能体任务在后台执行、事件持久化、SSE 实时广播与取消控制。
/// </summary>
/// <param name="store">本地 SQLite 存储。</param>
/// <param name="agentRegistry">智能体适配器注册表。</param>
/// <param name="environmentResolver">可选的外部运行时环境变量解析器。</param>
public sealed class TaskExecutionCoordinator(
    PeonySqliteStore store,
    AgentRegistry agentRegistry,
    ExternalAgentEnvironmentResolver? environmentResolver = null)
{
    private static readonly JsonSerializerOptions serializerOptions = new(JsonSerializerDefaults.Web);

    private readonly ConcurrentDictionary<Guid, CancellationTokenSource> _runningTasks = new();
    private readonly ConcurrentDictionary<Guid, ConcurrentDictionary<Guid, Channel<TaskEventRecord>>> _subscribers = new();

    /// <summary>
    /// 在后台启动一次智能体执行并流式记录所有事件。
    /// </summary>
    /// <param name="request">任务执行请求。</param>
    /// <param name="agentId">目标智能体标识。</param>
    public void StartRun(AgentRunRequest request, string agentId)
    {
        ArgumentNullException.ThrowIfNull(request);
        ArgumentException.ThrowIfNullOrWhiteSpace(agentId);

        CancellationTokenSource cts = new();
        if (this._runningTasks.TryGetValue(request.TaskId, out CancellationTokenSource? previous))
        {
            previous.Cancel();
            previous.Dispose();
        }

        this._runningTasks[request.TaskId] = cts;
        _ = Task.Run(() => this.ExecuteCoreAsync(request, agentId, cts), CancellationToken.None);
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

        cts.Cancel();
        cts.Dispose();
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
            IReadOnlyList<TaskEventRecord> history = await store.ListTaskEventsAsync(taskId, afterSeq, cancellationToken).ConfigureAwait(false);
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

    private async Task ExecuteCoreAsync(AgentRunRequest request, string agentId, CancellationTokenSource cts)
    {
        try
        {
            string userMessage = JsonSerializer.Serialize(new
            {
                content = request.Prompt,
                contextFiles = request.ContextFiles,
            }, serializerOptions);
            await this.PublishEventAsync(request.TaskId, "UserMessageEvent", userMessage, CancellationToken.None).ConfigureAwait(false);
            IAgentAdapter? adapter = agentRegistry.FindById(agentId) ?? agentRegistry.FindById("peony");
            if (adapter is null)
            {
                await this.PublishEventAsync(request.TaskId, new RunFailedEvent("agent_not_found", $"Agent '{agentId}' is not registered."), CancellationToken.None).ConfigureAwait(false);
                await store.UpdateTaskStateAsync(request.TaskId, "failed", null, CancellationToken.None).ConfigureAwait(false);
                return;
            }

            await store.UpdateTaskStateAsync(request.TaskId, "running", null, CancellationToken.None).ConfigureAwait(false);

            AgentRunRequest effectiveRequest = request;
            if (environmentResolver is not null)
            {
                IReadOnlyDictionary<string, string>? envVars = await environmentResolver
                    .ResolveAsync(adapter.Descriptor.Id, request, cts.Token)
                    .ConfigureAwait(false);
                if (envVars is not null)
                {
                    effectiveRequest = request with { EnvironmentVariables = envVars };
                }
            }

            string finalStatus = "completed";
            string? boundSessionId = null;

            await foreach (AgentRunEvent runEvent in adapter.RunAsync(effectiveRequest, cts.Token).ConfigureAwait(false))
            {
                if (runEvent is SessionBoundEvent sessionBound)
                {
                    boundSessionId = sessionBound.ExternalSessionId;
                }
                else if (runEvent is ApprovalRequiredEvent)
                {
                    await store.UpdateTaskStateAsync(request.TaskId, "approval", boundSessionId, CancellationToken.None).ConfigureAwait(false);
                }
                else if (runEvent is RunFailedEvent)
                {
                    finalStatus = "failed";
                }

                await this.PublishEventAsync(request.TaskId, runEvent, CancellationToken.None).ConfigureAwait(false);
            }

            await store.UpdateTaskStateAsync(request.TaskId, finalStatus, boundSessionId, CancellationToken.None).ConfigureAwait(false);
        }
        catch (OperationCanceledException)
        {
            await this.PublishEventAsync(request.TaskId, new RunFailedEvent("cancelled", "Task execution was cancelled."), CancellationToken.None).ConfigureAwait(false);
            await store.UpdateTaskStateAsync(request.TaskId, "cancelled", null, CancellationToken.None).ConfigureAwait(false);
        }
        catch (Exception ex)
        {
            await this.PublishEventAsync(request.TaskId, new RunFailedEvent("unexpected_error", ex.Message), CancellationToken.None).ConfigureAwait(false);
            await store.UpdateTaskStateAsync(request.TaskId, "failed", null, CancellationToken.None).ConfigureAwait(false);
        }
        finally
        {
            this._runningTasks.TryRemove(request.TaskId, out _);
            cts.Dispose();
        }
    }

    private Task PublishEventAsync(Guid taskId, AgentRunEvent runEvent, CancellationToken cancellationToken)
    {
        string payload = JsonSerializer.Serialize(runEvent, serializerOptions);
        string eventType = runEvent.GetType().Name;
        return this.PublishEventAsync(taskId, eventType, payload, cancellationToken);
    }

    private async Task PublishEventAsync(Guid taskId, string eventType, string payload, CancellationToken cancellationToken)
    {
        TaskEventRecord record = await store.AppendTaskEventAsync(taskId, eventType, payload, cancellationToken).ConfigureAwait(false);

        if (this._subscribers.TryGetValue(taskId, out ConcurrentDictionary<Guid, Channel<TaskEventRecord>>? taskSubscribers))
        {
            foreach (Channel<TaskEventRecord> channel in taskSubscribers.Values)
            {
                channel.Writer.TryWrite(record);
            }
        }
    }
}
