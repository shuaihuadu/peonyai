// Copyright (c) ShuaiHua Du. All rights reserved.

namespace PeonyAI.Codex;

/// <summary>
/// OpenAI Codex 本机智能体运行时适配器，支持 <c>codex app-server</c>（JSON-RPC 2.0 双向流式与审批）以及 <c>codex exec --json</c> 事件解析。
/// </summary>
/// <param name="processRunner">外部进程运行器。</param>
/// <param name="jsonRpcClientFactory">Stdio JSON-RPC 客户端工厂。</param>
/// <param name="approvalPolicy">统一审批决策策略。</param>
public sealed class CodexAgentAdapter(
    IExternalProcessRunner processRunner,
    IStdioJsonRpcClientFactory jsonRpcClientFactory,
    IApprovalPolicy approvalPolicy) : IAgentAdapter
{
    private static readonly AgentDescriptor descriptorInstance = new(
        "codex",
        "Codex",
        "OpenAI Codex 本机运行时（支持双向审批）",
        AgentOrigin.External,
        "#2563eb",
        new AgentCapabilities(true, true, true, false));

    /// <inheritdoc />
    public AgentDescriptor Descriptor => descriptorInstance;

    /// <inheritdoc />
    public Task<AgentAvailability> CheckAvailabilityAsync(CancellationToken cancellationToken = default)
    {
        return processRunner.ProbeAsync(
            "codex",
            "--version",
            "Install OpenAI Codex CLI (`codex`) to enable this runtime.",
            cancellationToken);
    }

    /// <inheritdoc />
    public async IAsyncEnumerable<AgentRunEvent> RunAsync(
        AgentRunRequest request,
        [EnumeratorCancellation] CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(request);
        AgentAvailability availability = await this.CheckAvailabilityAsync(cancellationToken).ConfigureAwait(false);
        if (!availability.IsAvailable)
        {
            yield return new RunFailedEvent("runtime_unavailable", availability.Message ?? "Codex CLI is not installed.");
            yield break;
        }

        System.Threading.Channels.Channel<AgentRunEvent> channel = System.Threading.Channels.Channel.CreateUnbounded<AgentRunEvent>();
        Task runTask = Task.Run(() => this.RunAppServerAsync(request, channel.Writer, cancellationToken), CancellationToken.None);

        await foreach (AgentRunEvent evt in channel.Reader.ReadAllAsync(cancellationToken).ConfigureAwait(false))
        {
            yield return evt;
        }

        await runTask.ConfigureAwait(false);
    }

    private async Task RunAppServerAsync(
        AgentRunRequest request,
        System.Threading.Channels.ChannelWriter<AgentRunEvent> writer,
        CancellationToken cancellationToken)
    {
        bool sessionApproved = request.ExecutionMode == AgentExecutionMode.AutoHandle;
        bool terminalEmitted = false;
        TaskCompletionSource<bool> turnFinished = new(TaskCreationOptions.RunContinuationsAsynchronously);
        IStdioJsonRpcClient? rpcClient = null;

        try
        {
            IInteractiveProcessSession session = processRunner.StartInteractive(
                "codex",
                ["app-server"],
                request.FolderPath,
                request.EnvironmentVariables,
                cancellationToken);

            rpcClient = jsonRpcClientFactory.Create(
                session,
                onNotification: message =>
                {
                    CodexAppServerFrame frame = ParseAppServerMessage(message.RawLine);
                    foreach (AgentRunEvent evt in frame.Events)
                    {
                        if (evt is RunCompletedEvent or RunFailedEvent)
                        {
                            terminalEmitted = true;
                            turnFinished.TrySetResult(true);
                        }

                        writer.TryWrite(evt);
                    }
                },
                onServerRequest: async message =>
                {
                    CodexAppServerFrame frame = ParseAppServerMessage(message.RawLine);
                    if (frame.PendingApproval is null || message.RawId is null)
                    {
                        return;
                    }

                    string decisionString = "decline";
                    if (sessionApproved)
                    {
                        decisionString = "accept";
                    }
                    else
                    {
                        ApprovalRequest approvalRequest = new(
                            Guid.CreateVersion7(),
                            request.TaskId,
                            frame.PendingApproval.Title,
                            "Codex approval request",
                            frame.PendingApproval.Preview);
                        ApprovalDecision decision = await approvalPolicy.EvaluateAsync(
                            request.ExecutionMode,
                            approvalRequest,
                            req => writer.TryWrite(new ApprovalRequiredEvent(
                                req.ApprovalId,
                                req.Title,
                                "Codex 请求执行受控操作，请确认是否放行。",
                                req.Preview)),
                            cancellationToken).ConfigureAwait(false);

                        if (decision.Action == ApprovalAction.AllowSession)
                        {
                            sessionApproved = true;
                            decisionString = "acceptForSession";
                        }
                        else if (decision.Action == ApprovalAction.AllowOnce)
                        {
                            decisionString = "accept";
                        }
                    }

                    if (rpcClient is not null)
                    {
                        await rpcClient.SendResponseAsync(
                            message.RawId.Value,
                            new { decision = decisionString },
                            cancellationToken).ConfigureAwait(false);
                    }
                });

            await using (rpcClient.ConfigureAwait(false))
            {
                rpcClient.StartReading(cancellationToken);
                writer.TryWrite(new StepUpdatedEvent("codex-app-server", "已启动本机 Codex app-server", $"Working directory: {request.FolderPath}", true));

                _ = await rpcClient.SendRequestAsync(
                    "initialize",
                    new { clientInfo = new { name = "PeonyAI", version = "0.1.0" } },
                    cancellationToken).ConfigureAwait(false);

                string? threadId = request.ExternalSessionId;
                JsonRpcMessage threadResponse = string.IsNullOrWhiteSpace(threadId)
                    ? await rpcClient.SendRequestAsync(
                        "thread/start",
                        new
                        {
                            cwd = request.FolderPath,
                            approvalPolicy = request.ExecutionMode == AgentExecutionMode.AutoHandle ? "never" : "on-request",
                            sandbox = request.ExecutionMode == AgentExecutionMode.PlanOnly ? "read-only" : "workspace-write",
                        },
                        cancellationToken).ConfigureAwait(false)
                    : await rpcClient.SendRequestAsync(
                        "thread/resume",
                        new { threadId },
                        cancellationToken).ConfigureAwait(false);

                CodexAppServerFrame threadFrame = ParseAppServerMessage(threadResponse.RawLine);
                if (!string.IsNullOrWhiteSpace(threadFrame.ThreadId))
                {
                    threadId = threadFrame.ThreadId;
                }

                foreach (AgentRunEvent evt in threadFrame.Events)
                {
                    writer.TryWrite(evt);
                }

                if (string.IsNullOrWhiteSpace(threadId))
                {
                    writer.TryWrite(new RunFailedEvent("codex_thread_error", "Codex app-server did not return a valid thread id."));
                    terminalEmitted = true;
                    return;
                }

                JsonRpcMessage turnStartResponse = await rpcClient.SendRequestAsync(
                    "turn/start",
                    new
                    {
                        threadId,
                        input = new object[] { new { type = "text", text = request.Prompt } },
                    },
                    cancellationToken).ConfigureAwait(false);

                if (turnStartResponse.Error is { ValueKind: JsonValueKind.Object } errorObj)
                {
                    string errMsg = errorObj.TryGetProperty("message", out JsonElement m) ? m.GetString() ?? "Codex turn/start failed." : "Codex turn/start failed.";
                    writer.TryWrite(new RunFailedEvent("codex_turn_error", errMsg));
                    terminalEmitted = true;
                    return;
                }

                using CancellationTokenRegistration cancelReg = cancellationToken.Register(() => turnFinished.TrySetCanceled(cancellationToken));
                _ = await Task.WhenAny(turnFinished.Task, rpcClient.WaitForReaderCompletionAsync()).ConfigureAwait(false);

                if (!terminalEmitted)
                {
                    string stderr = session.GetStandardErrorSnapshot();
                    if (!string.IsNullOrWhiteSpace(stderr))
                    {
                        writer.TryWrite(new RunFailedEvent("codex_app_server_error", stderr));
                    }
                    else
                    {
                        writer.TryWrite(new RunCompletedEvent("Completed"));
                    }
                }
            }
        }
        catch (OperationCanceledException) when (cancellationToken.IsCancellationRequested)
        {
            // Cancelled by user.
        }
        catch (Exception ex)
        {
            if (!terminalEmitted)
            {
                writer.TryWrite(new RunFailedEvent("codex_app_server_error", ex.Message));
            }
        }
        finally
        {
            writer.TryComplete();
        }
    }

    /// <summary>
    /// 解析 <c>codex app-server</c> 的单行 JSON-RPC 2.0 消息，提取统一事件、线程标识与服务端审批请求。
    /// </summary>
    /// <param name="line">JSON-RPC 单行文本。</param>
    /// <returns>解析后的结构化帧。</returns>
    public static CodexAppServerFrame ParseAppServerMessage(string line)
    {
        if (string.IsNullOrWhiteSpace(line))
        {
            return new CodexAppServerFrame([], null, null);
        }

        List<AgentRunEvent> events = [];
        string? threadId = null;
        CodexApprovalPrompt? approval = null;

        try
        {
            using JsonDocument doc = JsonDocument.Parse(line);
            JsonElement root = doc.RootElement;

            if (root.TryGetProperty("result", out JsonElement resultProp)
                && resultProp.TryGetProperty("thread", out JsonElement threadObj)
                && threadObj.TryGetProperty("id", out JsonElement tidProp))
            {
                threadId = tidProp.GetString();
                if (!string.IsNullOrWhiteSpace(threadId))
                {
                    events.Add(new SessionBoundEvent(threadId));
                }

                return new CodexAppServerFrame(events, threadId, null);
            }

            if (root.TryGetProperty("error", out JsonElement errProp))
            {
                string message = errProp.TryGetProperty("message", out JsonElement msgProp)
                    ? msgProp.GetString() ?? "Codex JSON-RPC error."
                    : "Codex JSON-RPC error.";
                events.Add(new RunFailedEvent("codex_rpc_error", message));
                return new CodexAppServerFrame(events, null, null);
            }

            string? method = root.TryGetProperty("method", out JsonElement methodProp) ? methodProp.GetString() : null;
            bool hasParams = root.TryGetProperty("params", out JsonElement paramsProp);

            if (string.Equals(method, "thread/started", StringComparison.Ordinal) && hasParams)
            {
                if (paramsProp.TryGetProperty("thread", out JsonElement th) && th.TryGetProperty("id", out JsonElement idEl))
                {
                    threadId = idEl.GetString();
                }
                else if (paramsProp.TryGetProperty("threadId", out JsonElement idEl2))
                {
                    threadId = idEl2.GetString();
                }

                if (!string.IsNullOrWhiteSpace(threadId))
                {
                    events.Add(new SessionBoundEvent(threadId));
                }
            }
            else if (string.Equals(method, "item/agentMessage/delta", StringComparison.Ordinal)
                && hasParams
                && paramsProp.TryGetProperty("delta", out JsonElement deltaProp))
            {
                string? delta = deltaProp.GetString();
                if (!string.IsNullOrEmpty(delta))
                {
                    events.Add(new TextDeltaEvent(delta));
                }
            }
            else if (method is "item/started" or "item/completed"
                && hasParams
                && paramsProp.TryGetProperty("item", out JsonElement itemProp))
            {
                string? itemType = itemProp.TryGetProperty("type", out JsonElement it) ? it.GetString() : null;
                if (itemType is "commandExecution" or "fileChange")
                {
                    bool finished = method == "item/completed";
                    string? itemId = ReadString(itemProp, "id");
                    string? status = ReadString(itemProp, "status");
                    int? exitCode = itemProp.TryGetProperty("exitCode", out JsonElement exitCodeValue) && exitCodeValue.ValueKind == JsonValueKind.Number
                        && exitCodeValue.TryGetInt32(out int code) ? code : null;
                    string? toolStatus = !finished ? "in_progress" : status switch
                    {
                        "completed" => exitCode is null or 0 ? "completed" : "failed",
                        "failed" or "declined" => "failed",
                        _ => null,
                    };
                    string title = itemType == "commandExecution" ? "Codex 命令执行" : "Codex 文件改动";
                    events.Add(new StepUpdatedEvent($"codex-tool-{itemId ?? itemType}", title, exitCode is null ? null : $"Exit code: {exitCode}", finished)
                    {
                        ToolStatus = string.IsNullOrWhiteSpace(itemId) ? null : toolStatus,
                    });
                }
            }
            else if (string.Equals(method, "turn/completed", StringComparison.Ordinal))
            {
                JsonElement turn = hasParams && paramsProp.TryGetProperty("turn", out JsonElement turnProp) ? turnProp : paramsProp;
                string? status = ReadString(turn, "status");
                events.Add(status is "failed" or "interrupted"
                    ? new RunFailedEvent(status == "interrupted" ? "cancelled" : "codex_turn_failed", "Codex did not complete the run.")
                    : new RunCompletedEvent("Completed"));
            }
            else if ((string.Equals(method, "item/commandExecution/requestApproval", StringComparison.Ordinal)
                || string.Equals(method, "item/fileChange/requestApproval", StringComparison.Ordinal))
                && root.TryGetProperty("id", out JsonElement reqIdProp))
            {
                object rpcId = reqIdProp.ValueKind == JsonValueKind.Number
                    ? reqIdProp.GetInt64()
                    : (object)(reqIdProp.GetString() ?? "0");
                string title = string.Equals(method, "item/fileChange/requestApproval", StringComparison.Ordinal)
                    ? "需要确认：Codex 修改文件"
                    : "需要确认：Codex 执行命令";
                string preview = hasParams ? paramsProp.GetRawText() : method ?? string.Empty;
                approval = new CodexApprovalPrompt(rpcId, title, preview);
            }
        }
        catch (JsonException)
        {
            // Ignore non-JSON log lines.
        }

        return new CodexAppServerFrame(events, threadId, approval);
    }

    /// <summary>
    /// 解析 Codex <c>exec --json</c> 输出的单行 JSONL 事件并映射为统一事件。
    /// </summary>
    /// <param name="line">标准输出单行文本。</param>
    /// <returns>映射后的事件集合。</returns>
    public static IReadOnlyList<AgentRunEvent> ParseJsonlLine(string line)
    {
        if (string.IsNullOrWhiteSpace(line))
        {
            return [];
        }

        List<AgentRunEvent> events = [];
        try
        {
            using JsonDocument doc = JsonDocument.Parse(line);
            JsonElement root = doc.RootElement;
            string? type = root.TryGetProperty("type", out JsonElement typeProp) ? typeProp.GetString() : null;

            if (string.Equals(type, "thread.started", StringComparison.Ordinal)
                && root.TryGetProperty("thread_id", out JsonElement threadProp))
            {
                string? threadId = threadProp.GetString();
                if (!string.IsNullOrWhiteSpace(threadId))
                {
                    events.Add(new SessionBoundEvent(threadId));
                }
            }
            else if (string.Equals(type, "item.completed", StringComparison.Ordinal)
                && root.TryGetProperty("item", out JsonElement itemProp))
            {
                string? itemType = itemProp.TryGetProperty("type", out JsonElement it) ? it.GetString() : null;
                if (string.Equals(itemType, "agent_message", StringComparison.Ordinal)
                    && itemProp.TryGetProperty("text", out JsonElement textProp))
                {
                    string? text = textProp.GetString();
                    if (!string.IsNullOrEmpty(text))
                    {
                        events.Add(new TextDeltaEvent(text));
                    }
                }
                else if (string.Equals(itemType, "command_execution", StringComparison.Ordinal))
                {
                    string cmd = itemProp.TryGetProperty("command", out JsonElement cmdProp) ? cmdProp.GetString() ?? "command" : "command";
                    events.Add(new StepUpdatedEvent("codex-cmd", $"已执行命令：{cmd}", null, true));
                }
            }
            else if (string.Equals(type, "turn.completed", StringComparison.Ordinal))
            {
                events.Add(new RunCompletedEvent("Completed"));
            }
            else if (string.Equals(type, "error", StringComparison.Ordinal))
            {
                string msg = root.TryGetProperty("message", out JsonElement msgProp) ? msgProp.GetString() ?? "Codex error." : "Codex error.";
                events.Add(new RunFailedEvent("codex_error", msg));
            }
        }
        catch (JsonException)
        {
            events.Add(new TextDeltaEvent(line + "\n"));
        }

        return events;
    }

    private static string? ReadString(JsonElement source, string name) => source.ValueKind == JsonValueKind.Object
        && source.TryGetProperty(name, out JsonElement value) && value.ValueKind == JsonValueKind.String ? value.GetString() : null;
}

/// <summary>
/// 表示从 <c>codex app-server</c> 收到的一次服务端审批提示。
/// </summary>
/// <param name="JsonRpcId">获取原始 JSON-RPC 请求标识。</param>
/// <param name="Title">获取确认卡片标题。</param>
/// <param name="Preview">获取操作预览内容。</param>
public sealed record CodexApprovalPrompt(object JsonRpcId, string Title, string Preview);

/// <summary>
/// 表示解析后的单条 <c>codex app-server</c> 消息帧。
/// </summary>
/// <param name="Events">获取映射出的统一事件列表。</param>
/// <param name="ThreadId">获取新绑定的线程标识。</param>
/// <param name="PendingApproval">获取需要响应的审批请求。</param>
public sealed record CodexAppServerFrame(
    IReadOnlyList<AgentRunEvent> Events,
    string? ThreadId,
    CodexApprovalPrompt? PendingApproval);
