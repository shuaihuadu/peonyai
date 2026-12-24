// Copyright (c) ShuaiHua Du. All rights reserved.

using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Logging.Abstractions;
using TaskReplyHistory = PeonyAI.TaskService.TaskReplyHistory;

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
    private readonly ConcurrentDictionary<Guid, ActiveRun> _runningTasks = new();
    private readonly ConcurrentDictionary<Guid, TaskEventDispatch> _dispatchByTask = new();
    private readonly SemaphoreSlim[] _mutationGates = Enumerable.Range(0, 64).Select(static _ => new SemaphoreSlim(1, 1)).ToArray();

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
    /// <returns>是否接受执行；重新生成期间不会开始普通执行。</returns>
    public bool StartRun(AgentRunRequest request, IAgentAdapter? adapter, string agentId) =>
        this.TryStartRun(request, adapter, agentId, null, default) is not null;

    internal bool StartWorkspaceConversation(AgentRunRequest request, IAgentAdapter? adapter, string agentId, Guid folderId, Guid? originalFolderId = null) =>
        this.TryStartRun(request.TaskId, request.Prompt, request.ContextFiles, agentId,
            adapter is null ? null : token => this.PrepareWorkspaceConversationAsync(request, adapter, folderId, originalFolderId, token),
            null, default, folderId) is not null;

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
        Action<string>? onTextDelta = null, CancellationToken cancellationToken = default) =>
        this.TryStartRun(request, adapter, agentId, onTextDelta, cancellationToken)
        ?? Task.FromResult<(string, string?)>(("failed", "Reply regeneration is already running."));

    private Task<(string Status, string? Error)>? TryStartRun(
        AgentRunRequest request, IAgentAdapter? adapter, string agentId,
        Action<string>? onTextDelta, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(request);
        return this.TryStartRun(request.TaskId, request.Prompt, request.ContextFiles, agentId,
            adapter is null ? null : token => this.PrepareWorkspaceRunAsync(request, adapter, token), onTextDelta, cancellationToken);
    }

    internal bool StartTextChat(Guid taskId, string agentId, string prompt, PeonyAgentAdapter adapter, string? providerId, string? modelId)
    {
        return this.TryStartRun(taskId, prompt, null, agentId, async token =>
        {
            TaskReplyHistory history = TaskReplyHistory.Read(await events.ListTaskEventsAsync(taskId, cancellationToken: token).ConfigureAwait(false));
            return adapter.RunTextAsync(providerId, modelId, history.Conversation, token);
        }, null, default) is not null;
    }

    private async ValueTask<IAsyncEnumerable<AgentRunEvent>> PrepareWorkspaceConversationAsync(
        AgentRunRequest request, IAgentAdapter adapter, Guid folderId, Guid? originalFolderId, CancellationToken cancellationToken = default)
    {
        IReadOnlyList<TaskEventRecord> records = await events.ListTaskEventsAsync(request.TaskId, cancellationToken: cancellationToken).ConfigureAwait(false);
        if (adapter is PeonyAgentAdapter peony)
        {
            TaskReplyHistory history = TaskReplyHistory.Read(records);
            history.Conversation.RemoveAt(history.Conversation.Count - 1);
            request = await this.ResolveRunEnvironmentAsync(request, adapter, cancellationToken).ConfigureAwait(false);
            return peony.RunWorkspaceAsync(request, history.Conversation, cancellationToken);
        }

        (string? sessionId, bool changedWorkspace) = ReadWorkspaceSession(records, folderId, originalFolderId);
        if (!adapter.Descriptor.Capabilities.SupportsSessionResume)
        {
            sessionId = null;
        }

        if (sessionId is null)
        {
            TaskReplyHistory history = TaskReplyHistory.Read(records);
            if (history.Conversation.Count > 1)
            {
                string transcript = JsonSerializer.Serialize(history.Conversation.Take(history.Conversation.Count - 1).Select(static message => new
                {
                    role = message.Role.Value,
                    text = message.Text,
                }), JsonDefaults.Web);
                request = request with { Prompt = $"Continue the conversation from this text history (JSON):\n{transcript}\n\nCurrent user message:\n{request.Prompt}" };
                if (changedWorkspace)
                {
                    await this.PublishEventAsync(request.TaskId, new StepUpdatedEvent("workspace-session-restarted",
                        "已用聊天文字接上新目录", "旧目录的附件、权限和工具状态未带入。", true), cancellationToken).ConfigureAwait(false);
                }
            }
        }

        request = request with { ExternalSessionId = sessionId, RequiresSingleUseApprovals = true };
        return await this.PrepareWorkspaceRunAsync(request, adapter, cancellationToken).ConfigureAwait(false);
    }

    private static (string? SessionId, bool ChangedWorkspace) ReadWorkspaceSession(
        IReadOnlyList<TaskEventRecord> records, Guid folderId, Guid? originalFolderId)
    {
        Guid? previousFolderId = originalFolderId;
        Guid? boundFolderId = null;
        string? boundSessionId = null;
        int currentMessage = records.Count - 1;
        while (currentMessage >= 0 && records[currentMessage].EventType != "UserMessageEvent")
        {
            currentMessage--;
        }

        for (int index = 0; index < currentMessage; index++)
        {
            TaskEventRecord record = records[index];
            if (record.EventType == "UserMessageEvent")
            {
                using JsonDocument payload = JsonDocument.Parse(record.PayloadJson);
                previousFolderId = payload.RootElement.TryGetProperty("workspaceFolderId", out JsonElement folder) && folder.ValueKind == JsonValueKind.String
                    ? folder.GetGuid()
                    : originalFolderId;
            }
            else if (record.EventType == nameof(SessionBoundEvent))
            {
                using JsonDocument payload = JsonDocument.Parse(record.PayloadJson);
                if (payload.RootElement.TryGetProperty("externalSessionId", out JsonElement session))
                {
                    boundSessionId = session.GetString();
                    boundFolderId = previousFolderId;
                }
            }
        }

        bool changedWorkspace = folderId != previousFolderId;
        return (!changedWorkspace && folderId == boundFolderId ? boundSessionId : null, changedWorkspace);
    }

    private async ValueTask<IAsyncEnumerable<AgentRunEvent>> PrepareWorkspaceRunAsync(
        AgentRunRequest request, IAgentAdapter adapter, CancellationToken cancellationToken = default)
    {
        request = await this.ResolveRunEnvironmentAsync(request, adapter, cancellationToken).ConfigureAwait(false);
        return adapter.RunAsync(request, cancellationToken);
    }

    private async ValueTask<AgentRunRequest> ResolveRunEnvironmentAsync(
        AgentRunRequest request, IAgentAdapter adapter, CancellationToken cancellationToken = default)
    {
        if (environmentResolver is not null)
        {
            IReadOnlyDictionary<string, string>? envVars = await environmentResolver
                .ResolveAsync(adapter.Descriptor.Id, request, cancellationToken).ConfigureAwait(false);
            if (envVars is not null)
            {
                request = request with { EnvironmentVariables = envVars };
            }
        }

        return request;
    }

    private Task<(string Status, string? Error)>? TryStartRun(
        Guid taskId, string prompt, IReadOnlyList<string>? contextFiles, string agentId,
        Func<CancellationToken, ValueTask<IAsyncEnumerable<AgentRunEvent>>>? prepareRun,
        Action<string>? onTextDelta, CancellationToken cancellationToken, Guid? workspaceFolderId = null)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(agentId);

        ActiveRun run = new(false, cancellationToken);
        ActiveRun? replaced = null;
        while (!this._runningTasks.TryAdd(taskId, run))
        {
            if (!this._runningTasks.TryGetValue(taskId, out ActiveRun? previous))
            {
                continue;
            }

            if (previous.IsRegeneration)
            {
                run.Dispose();
                return null;
            }

            if (this._runningTasks.TryUpdate(taskId, run, previous))
            {
                previous.Cancel();
                replaced = previous;
                break;
            }
        }

        return Task.Run(async () =>
        {
            if (replaced is not null)
            {
                await replaced.Completion.Task.ConfigureAwait(false);
            }

            return await this.ExecuteCoreAsync(taskId, prompt, contextFiles, agentId, prepareRun, run, onTextDelta, workspaceFolderId).ConfigureAwait(false);
        }, CancellationToken.None);
    }

    internal async Task<bool> TryStartRegenerationAsync(
        Guid taskId, TaskReplyHistory history, PeonyAgentAdapter adapter, string? providerId, string? modelId,
        CancellationToken cancellationToken = default)
    {
        ActiveRun run = new(true);
        if (!this._runningTasks.TryAdd(taskId, run))
        {
            run.Dispose();
            return false;
        }

        bool started = false;
        try
        {
            IReadOnlyList<TaskEventRecord> newer = await events.ListTaskEventsAsync(taskId, history.LastExecutionSeq, cancellationToken).ConfigureAwait(false);
            if (newer.Any(item => item.EventType != TaskReplyHistory.FeedbackChanged && !TaskService.IsWorkspaceMetadata(item)))
            {
                return false;
            }

            cancellationToken.ThrowIfCancellationRequested();
            _ = Task.Run(() => this.ExecuteRegenerationAsync(taskId, history, adapter, providerId, modelId, run), CancellationToken.None);
            started = true;
            return true;
        }
        finally
        {
            if (!started)
            {
                this.FinishRun(taskId, run);
            }
        }
    }

    internal bool IsRunning(Guid taskId) => this._runningTasks.ContainsKey(taskId);

    internal async ValueTask<TaskMutation> EnterMutationAsync(Guid taskId, CancellationToken cancellationToken = default)
    {
        SemaphoreSlim gate = this._mutationGates[(int)((uint)taskId.GetHashCode() % this._mutationGates.Length)];
        await gate.WaitAsync(cancellationToken).ConfigureAwait(false);
        return new(gate);
    }

    internal readonly struct TaskMutation(SemaphoreSlim gate) : IDisposable
    {
        public void Dispose() => gate.Release();
    }

    internal void CloseSubscriptions(Guid taskId)
    {
        if (this._dispatchByTask.TryRemove(taskId, out TaskEventDispatch? dispatch))
        {
            foreach (Channel<TaskEventRecord> channel in dispatch.Subscribers.Values)
            {
                channel.Writer.TryComplete();
            }
        }
    }

    /// <summary>
    /// 取消正在运行中的指定任务。
    /// </summary>
    /// <param name="taskId">任务标识。</param>
    /// <returns>如果找到运行中的任务并触发取消，返回 <see langword="true"/>。</returns>
    public bool Cancel(Guid taskId)
    {
        return this._runningTasks.TryGetValue(taskId, out ActiveRun? run) && run.Cancel();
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
        ConcurrentDictionary<Guid, Channel<TaskEventRecord>>? taskSubscribers = null;

        try
        {
            IReadOnlyList<TaskEventRecord> history;
            using (await this.EnterMutationAsync(taskId, cancellationToken).ConfigureAwait(false))
            {
                if (await tasks.GetTaskAsync(taskId, cancellationToken).ConfigureAwait(false) is null)
                {
                    yield break;
                }

                taskSubscribers = this.GetDispatch(taskId).Subscribers;
                taskSubscribers[subscriptionId] = channel;
                history = await events.ListTaskEventsAsync(taskId, afterSeq, cancellationToken).ConfigureAwait(false);
                if (!this._runningTasks.ContainsKey(taskId))
                {
                    TaskEventRecord? boundary = history.LastOrDefault(IsReplyBoundary);
                    if (boundary is null && afterSeq > 0)
                    {
                        IReadOnlyList<TaskEventRecord> fullHistory = await events.ListTaskEventsAsync(taskId, cancellationToken: cancellationToken).ConfigureAwait(false);
                        boundary = fullHistory.LastOrDefault(IsReplyBoundary);
                    }

                    if (boundary?.EventType == TaskReplyHistory.RegenerationStarted)
                    {
                        await this.FinishInterruptedRegenerationAsync(taskId, boundary.Seq, cancellationToken).ConfigureAwait(false);
                    }
                }
            }

            long lastSentSeq = afterSeq;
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
            taskSubscribers?.TryRemove(subscriptionId, out _);
            channel.Writer.TryComplete();
        }
    }

    private static bool IsReplyBoundary(TaskEventRecord record) => record.EventType is
        "UserMessageEvent" or nameof(RunCompletedEvent) or nameof(RunFailedEvent) or TaskReplyHistory.RegenerationStarted;

    private async Task FinishInterruptedRegenerationAsync(Guid taskId, long markerSeq, CancellationToken cancellationToken)
    {
        ActiveRun recovery = new(true);
        if (!this._runningTasks.TryAdd(taskId, recovery))
        {
            recovery.Dispose();
            return;
        }

        try
        {
            IReadOnlyList<TaskEventRecord> newer = await events.ListTaskEventsAsync(taskId, markerSeq, cancellationToken).ConfigureAwait(false);
            if (!newer.Any(IsReplyBoundary))
            {
                await this.PublishEventAsync(taskId, new RunFailedEvent("dependency_interrupted", "Reply regeneration was interrupted."), cancellationToken).ConfigureAwait(false);
            }
        }
        finally
        {
            this.FinishRun(taskId, recovery);
        }
    }

    private async Task<(string Status, string? Error)> ExecuteCoreAsync(
        Guid taskId, string prompt, IReadOnlyList<string>? contextFiles, string agentId,
        Func<CancellationToken, ValueTask<IAsyncEnumerable<AgentRunEvent>>>? prepareRun, ActiveRun run, Action<string>? onTextDelta, Guid? workspaceFolderId)
    {
        CancellationToken executionToken = run.Token;
        long start = Stopwatch.GetTimestamp();
        try
        {
            string userMessage = JsonSerializer.Serialize(new
            {
                content = prompt,
                contextFiles,
                workspaceFolderId,
            }, JsonDefaults.Web);
            await this.PublishEventAsync(taskId, "UserMessageEvent", userMessage, CancellationToken.None).ConfigureAwait(false);
            if (prepareRun is null)
            {
                string error = $"Agent '{agentId}' is not registered.";
                await this.PublishEventAsync(taskId, new RunFailedEvent("agent_not_found", error), CancellationToken.None).ConfigureAwait(false);
                await tasks.UpdateTaskStateAsync(taskId, "failed", null, CancellationToken.None).ConfigureAwait(false);
                logger.LogWarning("Task {TaskId} could not start because agent {AgentId} is not registered.", taskId, agentId);
                return ("failed", error);
            }

            await tasks.UpdateTaskStateAsync(taskId, "running", null, CancellationToken.None).ConfigureAwait(false);
            IAsyncEnumerable<AgentRunEvent> stream = await prepareRun(executionToken).ConfigureAwait(false);

            string finalStatus = "completed";
            string? runError = null;
            string? boundSessionId = null;
            string? agentFailureReason = null;
            RunCompletedEvent? completion = null;

            await foreach (AgentRunEvent runEvent in stream.ConfigureAwait(false))
            {
                if (runEvent is RunCompletedEvent completed)
                {
                    completion = completed;
                    continue;
                }

                if (runEvent is SessionBoundEvent sessionBound)
                {
                    boundSessionId = sessionBound.ExternalSessionId;
                }
                else if (runEvent is ApprovalRequiredEvent)
                {
                    await tasks.UpdateTaskStateAsync(taskId, "approval", boundSessionId, CancellationToken.None).ConfigureAwait(false);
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

                await this.PublishEventAsync(taskId, runEvent, CancellationToken.None).ConfigureAwait(false);
                if (runEvent is TextDeltaEvent delta)
                {
                    onTextDelta?.Invoke(delta.Delta);
                }
            }

            executionToken.ThrowIfCancellationRequested();
            if (finalStatus == "completed" && completion is not null)
            {
                await this.PublishEventAsync(taskId, WithCompletionTiming(completion, start), CancellationToken.None).ConfigureAwait(false);
            }

            await tasks.UpdateTaskStateAsync(taskId, finalStatus, boundSessionId, CancellationToken.None).ConfigureAwait(false);
            if (agentFailureReason is not null)
            {
                logger.LogWarning("Agent {AgentId} reported a failure for task {TaskId}: {Reason}.", agentId, taskId, agentFailureReason);
            }

            return (finalStatus, runError);
        }
        catch (OperationCanceledException) when (executionToken.IsCancellationRequested)
        {
            const string Error = "Task execution was cancelled.";
            await this.PublishEventAsync(taskId, new RunFailedEvent("cancelled", Error), CancellationToken.None).ConfigureAwait(false);
            await tasks.UpdateTaskStateAsync(taskId, "cancelled", null, CancellationToken.None).ConfigureAwait(false);
            return ("cancelled", Error);
        }
        catch (Exception ex)
        {
            bool dependencyInterrupted = ex is OperationCanceledException;
            string errorCode = dependencyInterrupted ? "dependency_interrupted" : "unexpected_error";
            string error = dependencyInterrupted ? "An agent dependency interrupted the operation." : ex.Message;
            logger.LogError("Agent {AgentId} failed unexpectedly while running task {TaskId}: {ErrorType}.", agentId, taskId, ex.GetType().Name);
            await this.PublishEventAsync(taskId, new RunFailedEvent(errorCode, error), CancellationToken.None).ConfigureAwait(false);
            await tasks.UpdateTaskStateAsync(taskId, "failed", null, CancellationToken.None).ConfigureAwait(false);
            return ("failed", error);
        }
        finally
        {
            this.FinishRun(taskId, run);
        }
    }

    private async Task ExecuteRegenerationAsync(Guid taskId, TaskReplyHistory history, PeonyAgentAdapter adapter, string? providerId, string? modelId, ActiveRun run)
    {
        long start = Stopwatch.GetTimestamp();
        try
        {
            string payload = JsonSerializer.Serialize(new { questionSeq = history.LatestQuestionSeq }, JsonDefaults.Web);
            await this.PublishEventAsync(taskId, TaskReplyHistory.RegenerationStarted, payload, CancellationToken.None).ConfigureAwait(false);
            RunCompletedEvent? completion = null;
            await foreach (AgentRunEvent item in adapter.RunTextAsync(providerId, modelId, history.Conversation, run.Token).ConfigureAwait(false))
            {
                run.Token.ThrowIfCancellationRequested();
                if (item is RunCompletedEvent completed)
                {
                    completion = completed;
                }
                else
                {
                    await this.PublishEventAsync(taskId, item, CancellationToken.None).ConfigureAwait(false);
                }
            }

            run.Token.ThrowIfCancellationRequested();
            if (completion is not null)
            {
                await this.PublishEventAsync(taskId, WithCompletionTiming(completion, start), CancellationToken.None).ConfigureAwait(false);
            }
        }
        catch (OperationCanceledException) when (run.Token.IsCancellationRequested)
        {
            await this.PublishEventAsync(taskId, new RunFailedEvent("cancelled", "Reply regeneration was cancelled."), CancellationToken.None).ConfigureAwait(false);
        }
        catch (Exception exception)
        {
            logger.LogError("Could not regenerate reply for task {TaskId}: {ErrorType}.", taskId, exception.GetType().Name);
            await this.PublishEventAsync(taskId, new RunFailedEvent("agent_execution_error", "Could not regenerate the reply."), CancellationToken.None).ConfigureAwait(false);
        }
        finally
        {
            this.FinishRun(taskId, run);
        }
    }

    private void FinishRun(Guid taskId, ActiveRun run)
    {
        this._runningTasks.TryRemove(new(taskId, run));
        run.Dispose();
        run.Completion.TrySetResult();
    }

    private static RunCompletedEvent WithCompletionTiming(RunCompletedEvent completion, long start) =>
        completion with { Timestamp = DateTimeOffset.UtcNow, DurationMilliseconds = (long)Stopwatch.GetElapsedTime(start).TotalMilliseconds };

    private Task PublishEventAsync(Guid taskId, AgentRunEvent runEvent, CancellationToken cancellationToken)
    {
        string payload = JsonSerializer.Serialize(runEvent, JsonDefaults.Web);
        string eventType = runEvent.GetType().Name;
        return this.PublishEventAsync(taskId, eventType, payload, cancellationToken);
    }

    internal async Task PublishEventAsync(Guid taskId, string eventType, string payload, CancellationToken cancellationToken)
    {
        TaskEventDispatch dispatch = this.GetDispatch(taskId);
        await dispatch.WriteGate.WaitAsync(cancellationToken).ConfigureAwait(false);
        try
        {
            TaskEventRecord record = await events.AppendTaskEventAsync(taskId, eventType, payload, cancellationToken).ConfigureAwait(false);
            foreach (Channel<TaskEventRecord> channel in dispatch.Subscribers.Values)
            {
                channel.Writer.TryWrite(record);
            }
        }
        finally
        {
            dispatch.WriteGate.Release();
        }
    }

    private TaskEventDispatch GetDispatch(Guid taskId) => this._dispatchByTask.GetOrAdd(taskId, static _ => new TaskEventDispatch());

    private sealed class TaskEventDispatch
    {
        internal ConcurrentDictionary<Guid, Channel<TaskEventRecord>> Subscribers { get; } = new();
        internal SemaphoreSlim WriteGate { get; } = new(1);
    }

    private sealed class ActiveRun(bool isRegeneration, CancellationToken cancellationToken = default) : IDisposable
    {
        private readonly CancellationTokenSource _source = CancellationTokenSource.CreateLinkedTokenSource(cancellationToken);
        private readonly object _gate = new();
        private bool _disposed;

        internal bool IsRegeneration => isRegeneration;
        internal CancellationToken Token => this._source.Token;
        internal TaskCompletionSource Completion { get; } = new(TaskCreationOptions.RunContinuationsAsynchronously);

        internal bool Cancel()
        {
            lock (this._gate)
            {
                if (this._disposed || this._source.IsCancellationRequested)
                {
                    return false;
                }

                this._source.Cancel();
                return true;
            }
        }

        public void Dispose()
        {
            lock (this._gate)
            {
                this._disposed = true;
                this._source.Dispose();
            }
        }
    }
}
