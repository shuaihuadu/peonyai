// Copyright (c) ShuaiHua Du. All rights reserved.

using System.Collections.Concurrent;
using System.Diagnostics;
using System.Runtime.CompilerServices;
using System.Text;
using System.Text.Json;
using System.Threading.Channels;
using PeonyAI.Abstractions.Agents;
using PeonyAI.Abstractions.Approvals;
using PeonyAI.Abstractions.Folders;
using PeonyAI.Abstractions.Processes;

namespace PeonyAI.AgentClientProtocol;

/// <summary>
/// 通用 Agent Client Protocol（ACP v1）本机智能体运行时适配器，通过 Stdio JSON-RPC 2.0 驱动任意兼容 ACP 的 Coding Agent，
/// 支持会话续跑、流式文本/步骤事件、双向权限审批以及受限工作目录文件读写回调。
/// </summary>
public sealed class AcpAgentAdapter : IAgentAdapter
{
    private const int SupportedProtocolVersion = 1;
    private static readonly JsonSerializerOptions jsonOptions = new(JsonSerializerDefaults.Web);

    private readonly AcpAgentOptions _options;
    private readonly IApprovalBroker _approvalBroker;
    private readonly AgentDescriptor _descriptor;

    /// <summary>
    /// 初始化 <see cref="AcpAgentAdapter"/> 实例。
    /// </summary>
    /// <param name="approvalBroker">统一权限审批协调器。</param>
    /// <param name="options">可选的 ACP 运行时启动配置。</param>
    public AcpAgentAdapter(IApprovalBroker approvalBroker, AcpAgentOptions? options = null)
    {
        ArgumentNullException.ThrowIfNull(approvalBroker);
        this._approvalBroker = approvalBroker;
        this._options = options ?? new AcpAgentOptions();
        this._descriptor = new AgentDescriptor(
            this._options.Id,
            this._options.Name,
            this._options.Description,
            AgentKind.External,
            this._options.AccentColor,
            new AgentCapabilities(true, true, true, true));
    }

    /// <inheritdoc />
    public AgentDescriptor Descriptor => this._descriptor;

    /// <inheritdoc />
    public Task<AgentAvailability> CheckAvailabilityAsync(CancellationToken cancellationToken = default)
    {
        string? command = this.ResolveCommand(null);
        if (string.IsNullOrWhiteSpace(command))
        {
            return Task.FromResult(new AgentAvailability(
                false,
                null,
                $"Configure an ACP executable via {AcpAgentOptions.CommandEnvironmentVariable} or AcpAgentOptions.Command to enable this runtime."));
        }

        string resolved = ExternalCliProcessRunner.ResolveExecutable(command);
        bool exists = Path.IsPathRooted(resolved) && File.Exists(resolved);
        return Task.FromResult(exists
            ? new AgentAvailability(true, $"ACP v{SupportedProtocolVersion} ({Path.GetFileName(resolved)})", "Ready")
            : new AgentAvailability(false, null, $"ACP executable '{command}' was not found on PATH."));
    }

    /// <inheritdoc />
    public async IAsyncEnumerable<AgentRunEvent> RunAsync(
        AgentRunRequest request,
        [EnumeratorCancellation] CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(request);

        string? command = this.ResolveCommand(request.EnvironmentVariables);
        if (string.IsNullOrWhiteSpace(command))
        {
            yield return new RunFailedEvent(
                "runtime_unavailable",
                $"No ACP executable configured. Set {AcpAgentOptions.CommandEnvironmentVariable} or register AcpAgentOptions.Command.");
            yield break;
        }

        string executable = ExternalCliProcessRunner.ResolveExecutable(command);
        if (!Path.IsPathRooted(executable) || !File.Exists(executable))
        {
            yield return new RunFailedEvent("runtime_unavailable", $"ACP executable '{command}' was not found on PATH.");
            yield break;
        }

        Channel<AgentRunEvent> channel = Channel.CreateUnbounded<AgentRunEvent>();
        Task runTask = Task.Run(
            () => this.ExecuteAcpSessionAsync(executable, request, channel.Writer, cancellationToken),
            CancellationToken.None);

        await foreach (AgentRunEvent evt in channel.Reader.ReadAllAsync(cancellationToken).ConfigureAwait(false))
        {
            yield return evt;
        }

        await runTask.ConfigureAwait(false);
    }

    /// <summary>
    /// 解析单行 ACP JSON-RPC 2.0 消息，提取统一事件、双向权限请求、客户端回调请求或 RPC 响应。
    /// </summary>
    /// <param name="line">标准输出单行 JSON 文本。</param>
    /// <returns>解析后的协议帧。</returns>
    public static AcpProtocolFrame ParseFrame(string line)
    {
        if (string.IsNullOrWhiteSpace(line))
        {
            return EmptyFrame();
        }

        try
        {
            using JsonDocument doc = JsonDocument.Parse(line);
            JsonElement root = doc.RootElement;
            if (root.ValueKind != JsonValueKind.Object)
            {
                return EmptyFrame();
            }

            string? method = root.TryGetProperty("method", out JsonElement methodProp) && methodProp.ValueKind == JsonValueKind.String
                ? methodProp.GetString()
                : null;
            bool hasId = root.TryGetProperty("id", out JsonElement idProp)
                && idProp.ValueKind is JsonValueKind.Number or JsonValueKind.String;

            if (string.IsNullOrWhiteSpace(method) && hasId)
            {
                long? responseId = TryGetLongId(idProp);
                if (root.TryGetProperty("error", out JsonElement errorProp) && errorProp.ValueKind == JsonValueKind.Object)
                {
                    string message = errorProp.TryGetProperty("message", out JsonElement msgProp)
                        ? msgProp.GetString() ?? "ACP JSON-RPC error."
                        : "ACP JSON-RPC error.";
                    return new AcpProtocolFrame([], null, null, null, null, responseId, null, message);
                }

                JsonElement? result = root.TryGetProperty("result", out JsonElement resultProp)
                    ? resultProp.Clone()
                    : null;
                return new AcpProtocolFrame([], null, null, null, null, responseId, result, null);
            }

            if (string.IsNullOrWhiteSpace(method))
            {
                return EmptyFrame();
            }

            JsonElement? parameters = root.TryGetProperty("params", out JsonElement paramsProp)
                ? paramsProp.Clone()
                : null;

            if (hasId && string.Equals(method, "session/request_permission", StringComparison.Ordinal))
            {
                AcpPermissionPrompt prompt = ParsePermissionPrompt(idProp.Clone(), parameters);
                return new AcpProtocolFrame([], prompt, null, null, null, null, null, null);
            }

            if (hasId)
            {
                return new AcpProtocolFrame([], null, idProp.Clone(), method, parameters, null, null, null);
            }

            if (string.Equals(method, "session/update", StringComparison.Ordinal) && parameters is JsonElement updateParams)
            {
                IReadOnlyList<AgentRunEvent> events = ParseSessionUpdate(updateParams);
                return new AcpProtocolFrame(events, null, null, null, null, null, null, null);
            }
        }
        catch (JsonException)
        {
            // Ignore non-JSON diagnostic lines written to stdout.
        }

        return EmptyFrame();
    }

    /// <summary>
    /// 根据审批结果从 ACP 提供的权限选项中选择最匹配的 <c>optionId</c>。
    /// </summary>
    /// <param name="options">ACP 服务端提供的权限选项列表。</param>
    /// <param name="action">用户或策略决定的审批动作。</param>
    /// <returns>命中的选项标识；若无匹配项返回 <see langword="null"/>（表示取消）。</returns>
    public static string? SelectPermissionOption(
        IReadOnlyList<AcpPermissionOption> options,
        ApprovalAction action)
    {
        ArgumentNullException.ThrowIfNull(options);
        if (options.Count == 0)
        {
            return null;
        }

        string[] preferredKinds = action switch
        {
            ApprovalAction.AllowOnce => ["allow_once", "allow_always"],
            ApprovalAction.AllowSession => ["allow_always", "allow_once"],
            ApprovalAction.Deny => ["reject_once", "reject_always"],
            _ => ["reject_once", "reject_always"],
        };

        foreach (string kind in preferredKinds)
        {
            AcpPermissionOption? matched = options.FirstOrDefault(o =>
                string.Equals(o.Kind, kind, StringComparison.OrdinalIgnoreCase));
            if (matched is not null)
            {
                return matched.OptionId;
            }
        }

        return null;
    }

    private async Task ExecuteAcpSessionAsync(
        string executable,
        AgentRunRequest request,
        ChannelWriter<AgentRunEvent> writer,
        CancellationToken cancellationToken)
    {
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

        foreach (string arg in this.ResolveArguments(request.EnvironmentVariables))
        {
            startInfo.ArgumentList.Add(arg);
        }

        if (this._options.EnvironmentVariables is not null)
        {
            foreach (KeyValuePair<string, string> pair in this._options.EnvironmentVariables)
            {
                startInfo.Environment[pair.Key] = pair.Value;
            }
        }

        if (request.EnvironmentVariables is not null)
        {
            foreach (KeyValuePair<string, string> pair in request.EnvironmentVariables)
            {
                if (!string.IsNullOrWhiteSpace(pair.Key))
                {
                    startInfo.Environment[pair.Key] = pair.Value;
                }
            }
        }

        using Process? process = Process.Start(startInfo);
        if (process is null)
        {
            writer.TryWrite(new RunFailedEvent("acp_start_failed", $"Failed to start ACP process '{executable}'."));
            writer.TryComplete();
            return;
        }

        ConcurrentDictionary<long, TaskCompletionSource<JsonElement>> pendingResponses = new();
        using SemaphoreSlim stdinLock = new(1, 1);
        long nextRpcId = 0;
        StringBuilder stderr = new();
        string? activeSessionId = null;

        async Task SendJsonAsync(object payload, CancellationToken ct)
        {
            string line = JsonSerializer.Serialize(payload, jsonOptions);
            await stdinLock.WaitAsync(ct).ConfigureAwait(false);
            try
            {
                await process.StandardInput.WriteLineAsync(line.AsMemory(), ct).ConfigureAwait(false);
                await process.StandardInput.FlushAsync(ct).ConfigureAwait(false);
            }
            finally
            {
                stdinLock.Release();
            }
        }

        async Task<JsonElement> SendRequestAsync(string method, object parameters, CancellationToken ct)
        {
            long id = Interlocked.Increment(ref nextRpcId);
            TaskCompletionSource<JsonElement> tcs = new(TaskCreationOptions.RunContinuationsAsynchronously);
            pendingResponses[id] = tcs;
            using CancellationTokenRegistration reg = ct.Register(() => tcs.TrySetCanceled(ct));

            await SendJsonAsync(new { jsonrpc = "2.0", id, method, @params = parameters }, ct).ConfigureAwait(false);
            return await tcs.Task.ConfigureAwait(false);
        }

        await using CancellationTokenRegistration cancelReg = cancellationToken.Register(() =>
        {
            if (!string.IsNullOrWhiteSpace(activeSessionId))
            {
                _ = Task.Run(async () =>
                {
                    try
                    {
                        await SendJsonAsync(
                            new
                            {
                                jsonrpc = "2.0",
                                method = "session/cancel",
                                @params = new { sessionId = activeSessionId },
                            },
                            CancellationToken.None).ConfigureAwait(false);
                    }
                    catch (Exception)
                    {
                        // Ignore cancel notification errors during teardown.
                    }
                }, CancellationToken.None);
            }

            ExternalCliProcessRunner.TryKillProcessTree(process);
        });

        Task stderrTask = Task.Run(async () =>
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
                // Ignore stderr drain failures during shutdown.
            }
        }, CancellationToken.None);

        List<Task> backgroundHandlers = [];
        Task readerTask = Task.Run(async () =>
        {
            try
            {
                string? line;
                while ((line = await process.StandardOutput.ReadLineAsync(cancellationToken).ConfigureAwait(false)) is not null)
                {
                    AcpProtocolFrame frame = ParseFrame(line);

                    foreach (AgentRunEvent evt in frame.Events)
                    {
                        writer.TryWrite(evt);
                    }

                    if (frame.ResponseId is long responseId && pendingResponses.TryRemove(responseId, out TaskCompletionSource<JsonElement>? tcs))
                    {
                        if (!string.IsNullOrWhiteSpace(frame.ResponseErrorMessage))
                        {
                            tcs.TrySetException(new InvalidOperationException(frame.ResponseErrorMessage));
                        }
                        else if (frame.ResponseResult is JsonElement resultElement)
                        {
                            tcs.TrySetResult(resultElement);
                        }
                        else
                        {
                            using JsonDocument emptyDoc = JsonDocument.Parse("{}");
                            tcs.TrySetResult(emptyDoc.RootElement.Clone());
                        }
                    }

                    if (frame.PermissionPrompt is AcpPermissionPrompt permissionPrompt)
                    {
                        Task handlerTask = Task.Run(
                            () => this.HandlePermissionRequestAsync(permissionPrompt, request, writer, SendJsonAsync, cancellationToken),
                            CancellationToken.None);
                        lock (backgroundHandlers)
                        {
                            backgroundHandlers.Add(handlerTask);
                        }
                    }
                    else if (frame.ClientRequestId is JsonElement reqId && !string.IsNullOrWhiteSpace(frame.ClientRequestMethod))
                    {
                        Task handlerTask = Task.Run(
                            () => HandleClientRequestAsync(reqId, frame.ClientRequestMethod, frame.ClientRequestParams, request, writer, SendJsonAsync, cancellationToken),
                            CancellationToken.None);
                        lock (backgroundHandlers)
                        {
                            backgroundHandlers.Add(handlerTask);
                        }
                    }
                }
            }
            catch (OperationCanceledException)
            {
                // Cancelled by caller.
            }
            finally
            {
                foreach (TaskCompletionSource<JsonElement> pending in pendingResponses.Values)
                {
                    pending.TrySetException(new InvalidOperationException("ACP process exited before responding."));
                }
            }
        }, CancellationToken.None);

        try
        {
            writer.TryWrite(new StepUpdatedEvent("acp-init", $"正在连接 {this._descriptor.DisplayName}", $"Command: {Path.GetFileName(executable)}", false));

            JsonElement initResult = await SendRequestAsync(
                "initialize",
                new
                {
                    protocolVersion = SupportedProtocolVersion,
                    clientCapabilities = new
                    {
                        fs = new
                        {
                            readTextFile = true,
                            writeTextFile = request.ExecutionMode != ExecutionMode.PlanOnly,
                        },
                        terminal = false,
                    },
                    clientInfo = new
                    {
                        name = "peonyai",
                        title = "Peony AI",
                        version = "0.1.0",
                    },
                },
                cancellationToken).ConfigureAwait(false);

            bool supportsLoadSession = initResult.TryGetProperty("agentCapabilities", out JsonElement capsProp)
                && capsProp.TryGetProperty("loadSession", out JsonElement loadProp)
                && loadProp.ValueKind == JsonValueKind.True;
            bool supportsResumeSession = capsProp.ValueKind == JsonValueKind.Object
                && capsProp.TryGetProperty("sessionCapabilities", out JsonElement sessionCaps)
                && sessionCaps.ValueKind == JsonValueKind.Object
                && sessionCaps.TryGetProperty("resume", out JsonElement resumeProp)
                && resumeProp.ValueKind == JsonValueKind.Object;

            if (!string.IsNullOrWhiteSpace(request.ExternalSessionId) && supportsResumeSession)
            {
                _ = await SendRequestAsync(
                    "session/resume",
                    new
                    {
                        sessionId = request.ExternalSessionId,
                        cwd = request.FolderPath,
                        mcpServers = Array.Empty<object>(),
                    },
                    cancellationToken).ConfigureAwait(false);
                activeSessionId = request.ExternalSessionId;
            }
            else if (!string.IsNullOrWhiteSpace(request.ExternalSessionId) && supportsLoadSession)
            {
                _ = await SendRequestAsync(
                    "session/load",
                    new
                    {
                        sessionId = request.ExternalSessionId,
                        cwd = request.FolderPath,
                        mcpServers = Array.Empty<object>(),
                    },
                    cancellationToken).ConfigureAwait(false);
                activeSessionId = request.ExternalSessionId;
            }
            else
            {
                JsonElement newSessionResult = await SendRequestAsync(
                    "session/new",
                    new
                    {
                        cwd = request.FolderPath,
                        mcpServers = Array.Empty<object>(),
                    },
                    cancellationToken).ConfigureAwait(false);
                activeSessionId = newSessionResult.TryGetProperty("sessionId", out JsonElement sessionIdProp)
                    ? sessionIdProp.GetString()
                    : null;
            }

            if (string.IsNullOrWhiteSpace(activeSessionId))
            {
                writer.TryWrite(new RunFailedEvent("acp_session_error", "ACP agent did not return a valid sessionId."));
                return;
            }

            writer.TryWrite(new SessionBoundEvent(activeSessionId));
            writer.TryWrite(new StepUpdatedEvent("acp-init", $"已连接 {this._descriptor.DisplayName}", $"Session: {activeSessionId}", true));

            JsonElement promptResult = await SendRequestAsync(
                "session/prompt",
                new
                {
                    sessionId = activeSessionId,
                    prompt = new object[]
                    {
                        new { type = "text", text = request.Prompt },
                    },
                },
                cancellationToken).ConfigureAwait(false);

            string stopReason = promptResult.TryGetProperty("stopReason", out JsonElement stopProp)
                ? stopProp.GetString() ?? "end_turn"
                : "end_turn";

            if (string.Equals(stopReason, "cancelled", StringComparison.OrdinalIgnoreCase))
            {
                writer.TryWrite(new RunFailedEvent("cancelled", "ACP prompt turn was cancelled."));
            }
            else if (string.Equals(stopReason, "refusal", StringComparison.OrdinalIgnoreCase))
            {
                writer.TryWrite(new RunFailedEvent("acp_refusal", "ACP agent refused to continue."));
            }
            else
            {
                writer.TryWrite(new RunCompletedEvent($"Completed ({stopReason})"));
            }
        }
        catch (OperationCanceledException)
        {
            writer.TryWrite(new RunFailedEvent("cancelled", "ACP execution was cancelled."));
        }
        catch (Exception ex)
        {
            string details = stderr.Length > 0 ? $"{ex.Message} ({stderr.ToString().Trim()})" : ex.Message;
            writer.TryWrite(new RunFailedEvent("acp_error", details));
        }
        finally
        {
            ExternalCliProcessRunner.TryKillProcessTree(process);
            await Task.WhenAll(readerTask, stderrTask).ConfigureAwait(false);
            Task[] handlers;
            lock (backgroundHandlers)
            {
                handlers = [.. backgroundHandlers];
            }

            if (handlers.Length > 0)
            {
                await Task.WhenAll(handlers).ConfigureAwait(false);
            }

            writer.TryComplete();
        }
    }

    private async Task HandlePermissionRequestAsync(
        AcpPermissionPrompt prompt,
        AgentRunRequest request,
        ChannelWriter<AgentRunEvent> writer,
        Func<object, CancellationToken, Task> sendJsonAsync,
        CancellationToken cancellationToken)
    {
        try
        {
            ApprovalAction decisionAction;
            if (request.ExecutionMode == ExecutionMode.PlanOnly)
            {
                decisionAction = ApprovalAction.Deny;
            }
            else if (request.ExecutionMode == ExecutionMode.AutoHandle)
            {
                decisionAction = ApprovalAction.AllowOnce;
            }
            else
            {
                ApprovalRequest approval = new(
                    Guid.CreateVersion7(),
                    request.TaskId,
                    prompt.ActionTitle,
                    prompt.Summary,
                    prompt.ToolCallId);
                Task<ApprovalDecision> approvalTask = this._approvalBroker.RequestApprovalAsync(approval, cancellationToken);
                writer.TryWrite(new ApprovalRequiredEvent(approval.ApprovalId, approval.Title, approval.Description, approval.Preview));
                ApprovalDecision decision = await approvalTask.ConfigureAwait(false);
                decisionAction = decision.Action;
            }

            string? selectedOptionId = SelectPermissionOption(prompt.Options, decisionAction);
            object outcome = selectedOptionId is not null
                ? new { outcome = "selected", optionId = selectedOptionId }
                : new { outcome = "cancelled" };

            await sendJsonAsync(
                new
                {
                    jsonrpc = "2.0",
                    id = prompt.RpcRequestId,
                    result = new { outcome },
                },
                cancellationToken).ConfigureAwait(false);
        }
        catch (OperationCanceledException)
        {
            try
            {
                await sendJsonAsync(
                    new
                    {
                        jsonrpc = "2.0",
                        id = prompt.RpcRequestId,
                        result = new { outcome = new { outcome = "cancelled" } },
                    },
                    CancellationToken.None).ConfigureAwait(false);
            }
            catch (Exception)
            {
                // Process already closing.
            }
        }
    }

    private static async Task HandleClientRequestAsync(
        JsonElement requestId,
        string method,
        JsonElement? parameters,
        AgentRunRequest request,
        ChannelWriter<AgentRunEvent> writer,
        Func<object, CancellationToken, Task> sendJsonAsync,
        CancellationToken cancellationToken)
    {
        try
        {
            if (string.Equals(method, "fs/read_text_file", StringComparison.Ordinal) && parameters is JsonElement readParams)
            {
                string? rawPath = readParams.TryGetProperty("path", out JsonElement pathProp) ? pathProp.GetString() : null;
                if (string.IsNullOrWhiteSpace(rawPath) || !IsPathInsideFolder(request.FolderPath, rawPath, out string fullPath))
                {
                    await SendErrorAsync(requestId, -32602, "Requested path is outside the authorized workspace folder.", sendJsonAsync, cancellationToken).ConfigureAwait(false);
                    return;
                }

                if (!File.Exists(fullPath))
                {
                    await SendErrorAsync(requestId, -32002, $"File not found: {rawPath}", sendJsonAsync, cancellationToken).ConfigureAwait(false);
                    return;
                }

                string content = await File.ReadAllTextAsync(fullPath, Encoding.UTF8, cancellationToken).ConfigureAwait(false);
                int? startLine = readParams.TryGetProperty("line", out JsonElement lineProp) && lineProp.TryGetInt32(out int lineVal) ? lineVal : null;
                int? limit = readParams.TryGetProperty("limit", out JsonElement limitProp) && limitProp.TryGetInt32(out int limitVal) ? limitVal : null;
                if (startLine is not null || limit is not null)
                {
                    string[] lines = content.Split('\n');
                    int skip = Math.Max(0, (startLine ?? 1) - 1);
                    IEnumerable<string> slice = lines.Skip(skip);
                    if (limit is > 0)
                    {
                        slice = slice.Take(limit.Value);
                    }

                    content = string.Join('\n', slice);
                }

                await sendJsonAsync(
                    new { jsonrpc = "2.0", id = requestId, result = new { content } },
                    cancellationToken).ConfigureAwait(false);
                return;
            }

            if (string.Equals(method, "fs/write_text_file", StringComparison.Ordinal) && parameters is JsonElement writeParams)
            {
                if (request.ExecutionMode == ExecutionMode.PlanOnly)
                {
                    await SendErrorAsync(requestId, -32600, "File writes are disabled in PlanOnly mode.", sendJsonAsync, cancellationToken).ConfigureAwait(false);
                    return;
                }

                string? rawPath = writeParams.TryGetProperty("path", out JsonElement pathProp) ? pathProp.GetString() : null;
                string content = writeParams.TryGetProperty("content", out JsonElement contentProp) ? contentProp.GetString() ?? string.Empty : string.Empty;
                if (string.IsNullOrWhiteSpace(rawPath) || !IsPathInsideFolder(request.FolderPath, rawPath, out string fullPath))
                {
                    await SendErrorAsync(requestId, -32602, "Requested path is outside the authorized workspace folder.", sendJsonAsync, cancellationToken).ConfigureAwait(false);
                    return;
                }

                bool existed = File.Exists(fullPath);
                string? directory = Path.GetDirectoryName(fullPath);
                if (!string.IsNullOrWhiteSpace(directory))
                {
                    Directory.CreateDirectory(directory);
                }

                await File.WriteAllTextAsync(fullPath, content, new UTF8Encoding(false), cancellationToken).ConfigureAwait(false);
                string relativePath = Path.GetRelativePath(request.FolderPath, fullPath);
                FileChangeRecord change = new(
                    Guid.CreateVersion7(),
                    request.TaskId,
                    relativePath,
                    existed ? FileChangeType.Modified : FileChangeType.Added,
                    null,
                    null,
                    false,
                    DateTimeOffset.UtcNow);
                writer.TryWrite(new FileChangedEvent(change));
                writer.TryWrite(new ArtifactProducedEvent(new ArtifactInfo(
                    $"acp-file-{Guid.CreateVersion7():N}",
                    Path.GetFileName(fullPath),
                    relativePath,
                    ArtifactKind.File)));

                await sendJsonAsync(
                    new { jsonrpc = "2.0", id = requestId, result = new { } },
                    cancellationToken).ConfigureAwait(false);
                return;
            }

            await SendErrorAsync(requestId, -32601, $"Unsupported ACP client method '{method}'.", sendJsonAsync, cancellationToken).ConfigureAwait(false);
        }
        catch (Exception ex)
        {
            await SendErrorAsync(requestId, -32603, ex.Message, sendJsonAsync, cancellationToken).ConfigureAwait(false);
        }
    }

    private static Task SendErrorAsync(
        JsonElement requestId,
        int code,
        string message,
        Func<object, CancellationToken, Task> sendJsonAsync,
        CancellationToken cancellationToken)
    {
        return sendJsonAsync(
            new
            {
                jsonrpc = "2.0",
                id = requestId,
                error = new { code, message },
            },
            cancellationToken);
    }

    private static bool IsPathInsideFolder(string rootFolder, string candidatePath, out string fullPath)
    {
        string normalizedRoot = Path.GetFullPath(rootFolder).TrimEnd(Path.DirectorySeparatorChar, Path.AltDirectorySeparatorChar);
        fullPath = Path.IsPathRooted(candidatePath)
            ? Path.GetFullPath(candidatePath)
            : Path.GetFullPath(Path.Combine(normalizedRoot, candidatePath));

        StringComparison comparison = OperatingSystem.IsWindows()
            ? StringComparison.OrdinalIgnoreCase
            : StringComparison.Ordinal;

        return string.Equals(fullPath, normalizedRoot, comparison)
            || fullPath.StartsWith(normalizedRoot + Path.DirectorySeparatorChar, comparison);
    }

    private static IReadOnlyList<AgentRunEvent> ParseSessionUpdate(JsonElement parameters)
    {
        if (!parameters.TryGetProperty("update", out JsonElement update) || update.ValueKind != JsonValueKind.Object)
        {
            return [];
        }

        string? updateType = update.TryGetProperty("sessionUpdate", out JsonElement typeProp)
            ? typeProp.GetString()
            : null;
        if (string.IsNullOrWhiteSpace(updateType))
        {
            return [];
        }

        switch (updateType)
        {
            case "agent_message_chunk":
            {
                string? text = ExtractContentChunkText(update);
                return string.IsNullOrEmpty(text) ? [] : [new TextDeltaEvent(text)];
            }

            case "agent_thought_chunk":
            {
                string? text = ExtractContentChunkText(update);
                return string.IsNullOrWhiteSpace(text)
                    ? []
                    : [new StepUpdatedEvent("acp-thought", "思考过程", text.Trim(), false)];
            }

            case "tool_call":
            case "tool_call_update":
            {
                string toolCallId = update.TryGetProperty("toolCallId", out JsonElement idProp)
                    ? idProp.GetString() ?? "tool"
                    : "tool";
                string title = update.TryGetProperty("title", out JsonElement titleProp) && !string.IsNullOrWhiteSpace(titleProp.GetString())
                    ? titleProp.GetString()!
                    : update.TryGetProperty("name", out JsonElement nameProp) && !string.IsNullOrWhiteSpace(nameProp.GetString())
                        ? nameProp.GetString()!
                        : "ACP 工具调用";
                string status = update.TryGetProperty("status", out JsonElement statusProp)
                    ? statusProp.GetString() ?? "in_progress"
                    : "in_progress";
                bool completed = string.Equals(status, "completed", StringComparison.OrdinalIgnoreCase)
                    || string.Equals(status, "failed", StringComparison.OrdinalIgnoreCase);
                return [new StepUpdatedEvent($"acp-tool-{toolCallId}", title, $"Status: {status}", completed)];
            }

            case "plan":
            {
                if (!update.TryGetProperty("entries", out JsonElement entriesProp) || entriesProp.ValueKind != JsonValueKind.Array)
                {
                    return [];
                }

                List<string> lines = [];
                foreach (JsonElement entry in entriesProp.EnumerateArray())
                {
                    string? content = entry.TryGetProperty("content", out JsonElement cProp) ? cProp.GetString() : null;
                    string status = entry.TryGetProperty("status", out JsonElement sProp) ? sProp.GetString() ?? "pending" : "pending";
                    if (!string.IsNullOrWhiteSpace(content))
                    {
                        lines.Add($"[{status}] {content}");
                    }
                }

                return lines.Count > 0
                    ? [new StepUpdatedEvent("acp-plan", "执行计划更新", string.Join(" | ", lines), false)]
                    : [];
            }

            default:
                return [];
        }
    }

    private static AcpPermissionPrompt ParsePermissionPrompt(JsonElement rpcRequestId, JsonElement? parameters)
    {
        string sessionId = string.Empty;
        string toolCallId = "tool";
        string title = "ACP 权限确认";
        string summary = "ACP agent requested permission to execute a tool.";
        List<AcpPermissionOption> options = [];

        if (parameters is JsonElement root && root.ValueKind == JsonValueKind.Object)
        {
            if (root.TryGetProperty("sessionId", out JsonElement sidProp))
            {
                sessionId = sidProp.GetString() ?? string.Empty;
            }

            if (root.TryGetProperty("toolCall", out JsonElement toolCallProp) && toolCallProp.ValueKind == JsonValueKind.Object)
            {
                if (toolCallProp.TryGetProperty("toolCallId", out JsonElement tcIdProp))
                {
                    toolCallId = tcIdProp.GetString() ?? toolCallId;
                }

                if (toolCallProp.TryGetProperty("title", out JsonElement titleProp) && !string.IsNullOrWhiteSpace(titleProp.GetString()))
                {
                    title = titleProp.GetString()!;
                }
                else if (toolCallProp.TryGetProperty("name", out JsonElement nameProp) && !string.IsNullOrWhiteSpace(nameProp.GetString()))
                {
                    title = nameProp.GetString()!;
                }

                if (toolCallProp.TryGetProperty("rawInput", out JsonElement rawInputProp) && rawInputProp.ValueKind != JsonValueKind.Null)
                {
                    summary = rawInputProp.GetRawText();
                }
            }

            if (root.TryGetProperty("options", out JsonElement optionsProp) && optionsProp.ValueKind == JsonValueKind.Array)
            {
                foreach (JsonElement opt in optionsProp.EnumerateArray())
                {
                    string? optionId = opt.TryGetProperty("optionId", out JsonElement oidProp) ? oidProp.GetString() : null;
                    string? name = opt.TryGetProperty("name", out JsonElement optNameProp) ? optNameProp.GetString() : null;
                    string? kind = opt.TryGetProperty("kind", out JsonElement kindProp) ? kindProp.GetString() : null;
                    if (!string.IsNullOrWhiteSpace(optionId) && !string.IsNullOrWhiteSpace(kind))
                    {
                        options.Add(new AcpPermissionOption(optionId, name ?? optionId, kind));
                    }
                }
            }
        }

        return new AcpPermissionPrompt(rpcRequestId, sessionId, toolCallId, title, summary, options);
    }

    private static string? ExtractContentChunkText(JsonElement update)
    {
        if (!update.TryGetProperty("content", out JsonElement contentProp) || contentProp.ValueKind != JsonValueKind.Object)
        {
            return null;
        }

        string? blockType = contentProp.TryGetProperty("type", out JsonElement typeProp)
            ? typeProp.GetString()
            : null;
        if (!string.Equals(blockType, "text", StringComparison.OrdinalIgnoreCase))
        {
            return null;
        }

        return contentProp.TryGetProperty("text", out JsonElement textProp) ? textProp.GetString() : null;
    }

    private static long? TryGetLongId(JsonElement idElement)
    {
        if (idElement.ValueKind == JsonValueKind.Number && idElement.TryGetInt64(out long numericId))
        {
            return numericId;
        }

        if (idElement.ValueKind == JsonValueKind.String && long.TryParse(idElement.GetString(), out long parsedId))
        {
            return parsedId;
        }

        return null;
    }

    private static AcpProtocolFrame EmptyFrame() => new([], null, null, null, null, null, null, null);

    private string? ResolveCommand(IReadOnlyDictionary<string, string>? requestEnv)
    {
        if (requestEnv is not null
            && requestEnv.TryGetValue(AcpAgentOptions.CommandEnvironmentVariable, out string? overrideCmd)
            && !string.IsNullOrWhiteSpace(overrideCmd))
        {
            return overrideCmd.Trim();
        }

        if (!string.IsNullOrWhiteSpace(this._options.Command))
        {
            return this._options.Command.Trim();
        }

        string? envCmd = Environment.GetEnvironmentVariable(AcpAgentOptions.CommandEnvironmentVariable);
        return string.IsNullOrWhiteSpace(envCmd) ? null : envCmd.Trim();
    }

    private IReadOnlyList<string> ResolveArguments(IReadOnlyDictionary<string, string>? requestEnv)
    {
        if (requestEnv is not null
            && requestEnv.TryGetValue(AcpAgentOptions.ArgumentsEnvironmentVariable, out string? overrideArgs)
            && !string.IsNullOrWhiteSpace(overrideArgs))
        {
            return overrideArgs.Split(' ', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries);
        }

        if (this._options.Arguments is { Count: > 0 })
        {
            return this._options.Arguments;
        }

        string? envArgs = Environment.GetEnvironmentVariable(AcpAgentOptions.ArgumentsEnvironmentVariable);
        return string.IsNullOrWhiteSpace(envArgs)
            ? []
            : envArgs.Split(' ', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries);
    }
}
