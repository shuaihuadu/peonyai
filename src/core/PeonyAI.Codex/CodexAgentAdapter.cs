// Copyright (c) ShuaiHua Du. All rights reserved.

using System.Diagnostics;
using System.Runtime.CompilerServices;
using System.Text;
using System.Text.Json;
using PeonyAI.Abstractions.Agents;
using PeonyAI.Abstractions.Approvals;
using PeonyAI.Abstractions.Processes;

namespace PeonyAI.Codex;

/// <summary>
/// OpenAI Codex 本机智能体运行时适配器，支持 <c>codex app-server</c>（JSON-RPC 2.0 双向流式与审批）以及 <c>codex exec --json</c> 事件解析。
/// </summary>
/// <param name="approvalBroker">可选人机确认审批代理。</param>
public sealed class CodexAgentAdapter(IApprovalBroker? approvalBroker = null) : IAgentAdapter
{
    private static readonly AgentDescriptor descriptorInstance = new(
        "codex",
        "Codex",
        "OpenAI Codex 本机运行时（支持双向审批）",
        AgentKind.External,
        "#2563eb",
        new AgentCapabilities(true, true, true, false));

    /// <inheritdoc />
    public AgentDescriptor Descriptor => descriptorInstance;

    /// <inheritdoc />
    public Task<AgentAvailability> CheckAvailabilityAsync(CancellationToken cancellationToken = default)
    {
        return ExternalCliProcessRunner.ProbeAsync(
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

        string executable = ExternalCliProcessRunner.ResolveExecutable("codex");
        ProcessStartInfo startInfo = new()
        {
            FileName = executable,
            WorkingDirectory = request.FolderPath,
            RedirectStandardInput = true,
            RedirectStandardOutput = true,
            RedirectStandardError = true,
            UseShellExecute = false,
            CreateNoWindow = true,
            StandardInputEncoding = Encoding.UTF8,
            StandardOutputEncoding = Encoding.UTF8,
            StandardErrorEncoding = Encoding.UTF8,
        };
        startInfo.ArgumentList.Add("app-server");

        using Process? process = Process.Start(startInfo);
        if (process is null)
        {
            yield return new RunFailedEvent("codex_launch_failed", "Failed to start `codex app-server`.");
            yield break;
        }

        await using CancellationTokenRegistration cancelReg = cancellationToken.Register(() => ExternalCliProcessRunner.TryKillProcessTree(process));

        StringBuilder stderr = new();
        Task stderrTask = Task.Run(
            async () =>
            {
                try
                {
                    string err = await process.StandardError.ReadToEndAsync(CancellationToken.None).ConfigureAwait(false);
                    if (!string.IsNullOrWhiteSpace(err))
                    {
                        lock (stderr)
                        {
                            stderr.Append(err);
                        }
                    }
                }
                catch (Exception)
                {
                    // Ignore stderr drain failures during teardown.
                }
            },
            CancellationToken.None);

        yield return new StepUpdatedEvent("codex-app-server", "已启动本机 Codex app-server", $"Working directory: {request.FolderPath}", true);

        bool sessionApproved = request.ExecutionMode == ExecutionMode.AutoHandle;
        bool terminalEmitted = false;

        try
        {
            await WriteJsonRpcAsync(
                process.StandardInput,
                new
                {
                    jsonrpc = "2.0",
                    id = 1,
                    method = "initialize",
                    @params = new { clientInfo = new { name = "PeonyAI", version = "0.1.0" } },
                },
                cancellationToken).ConfigureAwait(false);

            string? threadId = request.ExternalSessionId;
            if (string.IsNullOrWhiteSpace(threadId))
            {
                await WriteJsonRpcAsync(
                    process.StandardInput,
                    new
                    {
                        jsonrpc = "2.0",
                        id = 2,
                        method = "thread/start",
                        @params = new
                        {
                            cwd = request.FolderPath,
                            approvalPolicy = request.ExecutionMode == ExecutionMode.AutoHandle ? "never" : "on-request",
                            sandbox = request.ExecutionMode == ExecutionMode.PlanOnly ? "read-only" : "workspace-write",
                        },
                    },
                    cancellationToken).ConfigureAwait(false);
            }
            else
            {
                await WriteJsonRpcAsync(
                    process.StandardInput,
                    new
                    {
                        jsonrpc = "2.0",
                        id = 2,
                        method = "thread/resume",
                        @params = new { threadId },
                    },
                    cancellationToken).ConfigureAwait(false);
            }

            bool turnSent = false;
            string? line;
            while ((line = await process.StandardOutput.ReadLineAsync(cancellationToken).ConfigureAwait(false)) is not null)
            {
                CodexAppServerFrame frame = ParseAppServerMessage(line);

                if (!string.IsNullOrWhiteSpace(frame.ThreadId))
                {
                    threadId = frame.ThreadId;
                }

                foreach (AgentRunEvent evt in frame.Events)
                {
                    if (evt is RunCompletedEvent or RunFailedEvent)
                    {
                        terminalEmitted = true;
                    }

                    yield return evt;
                }

                if (!turnSent && !string.IsNullOrWhiteSpace(threadId))
                {
                    turnSent = true;
                    await WriteJsonRpcAsync(
                        process.StandardInput,
                        new
                        {
                            jsonrpc = "2.0",
                            id = 3,
                            method = "turn/start",
                            @params = new
                            {
                                threadId,
                                input = new object[] { new { type = "text", text = request.Prompt } },
                            },
                        },
                        cancellationToken).ConfigureAwait(false);
                }

                if (frame.PendingApproval is not null)
                {
                    string decisionString = "decline";
                    if (request.ExecutionMode == ExecutionMode.PlanOnly)
                    {
                        decisionString = "decline";
                    }
                    else if (sessionApproved || approvalBroker is null)
                    {
                        decisionString = "accept";
                    }
                    else
                    {
                        Guid approvalId = Guid.CreateVersion7();
                        Task<ApprovalDecision> approvalTask = approvalBroker.RequestApprovalAsync(
                            new ApprovalRequest(approvalId, request.TaskId, frame.PendingApproval.Title, "Codex approval request", frame.PendingApproval.Preview),
                            cancellationToken);

                        yield return new ApprovalRequiredEvent(
                            approvalId,
                            frame.PendingApproval.Title,
                            "Codex 请求执行受控操作，请确认是否放行。",
                            frame.PendingApproval.Preview);

                        ApprovalDecision decision = await approvalTask.ConfigureAwait(false);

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

                    await WriteJsonRpcAsync(
                        process.StandardInput,
                        new
                        {
                            jsonrpc = "2.0",
                            id = frame.PendingApproval.JsonRpcId,
                            result = new { decision = decisionString },
                        },
                        cancellationToken).ConfigureAwait(false);
                }

                if (terminalEmitted)
                {
                    break;
                }
            }
        }
        finally
        {
            ExternalCliProcessRunner.TryKillProcessTree(process);
            await stderrTask.ConfigureAwait(false);
        }

        if (!terminalEmitted)
        {
            if (stderr.Length > 0)
            {
                yield return new RunFailedEvent("codex_app_server_error", stderr.ToString().Trim());
            }
            else
            {
                yield return new RunCompletedEvent("Completed");
            }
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
            else if (string.Equals(method, "item/completed", StringComparison.Ordinal)
                && hasParams
                && paramsProp.TryGetProperty("item", out JsonElement itemProp))
            {
                string? itemType = itemProp.TryGetProperty("type", out JsonElement it) ? it.GetString() : null;
                if (string.Equals(itemType, "commandExecution", StringComparison.Ordinal))
                {
                    string cmd = itemProp.TryGetProperty("command", out JsonElement cmdProp) ? cmdProp.GetString() ?? "command" : "command";
                    events.Add(new StepUpdatedEvent("codex-cmd", $"Codex 执行命令：{cmd}", null, true));
                }
                else if (string.Equals(itemType, "fileChange", StringComparison.Ordinal))
                {
                    events.Add(new StepUpdatedEvent("codex-file", "Codex 已应用文件改动", null, true));
                }
            }
            else if (string.Equals(method, "turn/completed", StringComparison.Ordinal))
            {
                events.Add(new RunCompletedEvent("Completed"));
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

    private static async Task WriteJsonRpcAsync(StreamWriter writer, object payload, CancellationToken cancellationToken)
    {
        string json = JsonSerializer.Serialize(payload);
        await writer.WriteLineAsync(json.AsMemory(), cancellationToken).ConfigureAwait(false);
        await writer.FlushAsync(cancellationToken).ConfigureAwait(false);
    }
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
