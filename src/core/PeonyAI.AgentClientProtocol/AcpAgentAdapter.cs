// Copyright (c) ShuaiHua Du. All rights reserved.

namespace PeonyAI.AgentClientProtocol;

/// <summary>
/// 通用 Agent Client Protocol（ACP v1）本机智能体运行时适配器，通过 Stdio JSON-RPC 2.0 驱动任意兼容 ACP 的 Coding Agent，
/// 支持会话续跑、流式文本/步骤事件、双向权限审批以及受限工作目录文件读写回调。
/// </summary>
public sealed class AcpAgentAdapter : IAgentAdapter
{
    private const int SupportedProtocolVersion = 1;

    private readonly AcpAgentOptions _options;
    private readonly IApprovalPolicy _approvalPolicy;
    private readonly IWorkspaceFileGuard _fileGuard;
    private readonly IExternalProcessRunner _processRunner;
    private readonly IStdioJsonRpcClientFactory _jsonRpcClientFactory;
    private readonly AgentDescriptor _descriptor;

    /// <summary>
    /// 初始化 <see cref="AcpAgentAdapter"/> 实例。
    /// </summary>
    /// <param name="processRunner">外部进程运行器。</param>
    /// <param name="jsonRpcClientFactory">Stdio JSON-RPC 客户端工厂。</param>
    /// <param name="approvalPolicy">统一审批决策策略。</param>
    /// <param name="fileGuard">工作区文件边界保护与自动备份服务。</param>
    /// <param name="options">可选的 ACP 运行时启动配置。</param>
    public AcpAgentAdapter(
        IExternalProcessRunner processRunner,
        IStdioJsonRpcClientFactory jsonRpcClientFactory,
        IApprovalPolicy approvalPolicy,
        IWorkspaceFileGuard fileGuard,
        AcpAgentOptions? options = null)
    {
        ArgumentNullException.ThrowIfNull(processRunner);
        ArgumentNullException.ThrowIfNull(jsonRpcClientFactory);
        ArgumentNullException.ThrowIfNull(approvalPolicy);
        ArgumentNullException.ThrowIfNull(fileGuard);

        this._processRunner = processRunner;
        this._jsonRpcClientFactory = jsonRpcClientFactory;
        this._approvalPolicy = approvalPolicy;
        this._fileGuard = fileGuard;
        this._options = options ?? new AcpAgentOptions();
        this._descriptor = new AgentDescriptor(
            this._options.Id,
            this._options.Name,
            this._options.Description,
            AgentOrigin.External,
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

        string resolved = this._processRunner.ExecutableLocator.Resolve(command);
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

        string executable = this._processRunner.ExecutableLocator.Resolve(command);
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
        ApprovalAction action) => SelectPermissionOption(options, action, false);

    /// <summary>
    /// 根据审批结果选择权限选项，不把单次确认扩大为持久授权。
    /// </summary>
    /// <param name="options">ACP 服务端提供的权限选项。</param>
    /// <param name="action">用户或策略决定的审批动作。</param>
    /// <param name="singleUse">为真时只接受单次允许或单次拒绝。</param>
    /// <returns>匹配的选项标识；没有匹配项时返回空值并取消。</returns>
    public static string? SelectPermissionOption(
        IReadOnlyList<AcpPermissionOption> options,
        ApprovalAction action,
        bool singleUse)
    {
        ArgumentNullException.ThrowIfNull(options);
        if (options.Count == 0)
        {
            return null;
        }

        string[] preferredBehaviors = action switch
        {
            ApprovalAction.AllowOnce => ["allow_once", "allow_always"],
            ApprovalAction.AllowSession => ["allow_always", "allow_once"],
            ApprovalAction.Deny => ["reject_once", "reject_always"],
            _ => ["reject_once", "reject_always"],
        };

        foreach (string behavior in preferredBehaviors)
        {
            if (singleUse && behavior.EndsWith("_always", StringComparison.Ordinal))
            {
                continue;
            }

            AcpPermissionOption? matched = options.FirstOrDefault(o =>
                string.Equals(o.Behavior, behavior, StringComparison.OrdinalIgnoreCase));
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
        Dictionary<string, string> mergedEnv = new(StringComparer.Ordinal);
        if (this._options.EnvironmentVariables is not null)
        {
            foreach (KeyValuePair<string, string> pair in this._options.EnvironmentVariables)
            {
                mergedEnv[pair.Key] = pair.Value;
            }
        }

        if (request.EnvironmentVariables is not null)
        {
            foreach (KeyValuePair<string, string> pair in request.EnvironmentVariables)
            {
                if (!string.IsNullOrWhiteSpace(pair.Key))
                {
                    mergedEnv[pair.Key] = pair.Value;
                }
            }
        }

        string? activeSessionId = null;
        IStdioJsonRpcClient? rpcClient = null;
        IInteractiveProcessSession? session = null;

        try
        {
            session = this._processRunner.StartInteractive(
                executable,
                this.ResolveArguments(request.EnvironmentVariables),
                request.FolderPath,
                mergedEnv.Count > 0 ? mergedEnv : null,
                cancellationToken);

            rpcClient = this._jsonRpcClientFactory.Create(
                session,
                onNotification: message =>
                {
                    AcpProtocolFrame frame = ParseFrame(message.RawLine);
                    foreach (AgentRunEvent evt in frame.Events)
                    {
                        writer.TryWrite(evt);
                    }
                },
                onServerRequest: async message =>
                {
                    if (rpcClient is null)
                    {
                        return;
                    }

                    AcpProtocolFrame frame = ParseFrame(message.RawLine);
                    foreach (AgentRunEvent evt in frame.Events)
                    {
                        writer.TryWrite(evt);
                    }

                    if (frame.PermissionPrompt is AcpPermissionPrompt permissionPrompt)
                    {
                        await this.HandlePermissionRequestAsync(permissionPrompt, request, writer, rpcClient, cancellationToken).ConfigureAwait(false);
                    }
                    else if (frame.ClientRequestId is JsonElement reqId && !string.IsNullOrWhiteSpace(frame.ClientRequestMethod))
                    {
                        await this.HandleClientRequestAsync(reqId, frame.ClientRequestMethod, frame.ClientRequestParams, request, writer, rpcClient, cancellationToken).ConfigureAwait(false);
                    }
                });

            await using (rpcClient.ConfigureAwait(false))
            {
                rpcClient.StartReading(cancellationToken);

                await using CancellationTokenRegistration cancelReg = cancellationToken.Register(() =>
                {
                    if (!string.IsNullOrWhiteSpace(activeSessionId))
                    {
                        _ = Task.Run(async () =>
                        {
                            try
                            {
                                await rpcClient.SendNotificationAsync(
                                    "session/cancel",
                                    new { sessionId = activeSessionId },
                                    CancellationToken.None).ConfigureAwait(false);
                            }
                            catch (Exception)
                            {
                                // Ignore cancel notification errors during teardown.
                            }
                        }, CancellationToken.None);
                    }

                    session.KillProcessTree();
                });

                async Task<JsonElement> SendAcpRequestAsync(string method, object parameters)
                {
                    JsonRpcMessage response = await rpcClient.SendRequestAsync(method, parameters, cancellationToken).ConfigureAwait(false);
                    if (response.Error is JsonElement errorObj)
                    {
                        string msg = errorObj.TryGetProperty("message", out JsonElement msgProp)
                            ? msgProp.GetString() ?? $"ACP '{method}' failed."
                            : $"ACP '{method}' failed.";
                        throw new InvalidOperationException(msg);
                    }

                    if (response.Result is JsonElement resultElement)
                    {
                        return resultElement;
                    }

                    using JsonDocument emptyDoc = JsonDocument.Parse("{}");
                    return emptyDoc.RootElement.Clone();
                }

                writer.TryWrite(new StepUpdatedEvent("acp-init", $"正在连接 {this._descriptor.DisplayName}", $"Command: {Path.GetFileName(executable)}", false));

                JsonElement initResult = await SendAcpRequestAsync(
                    "initialize",
                    new
                    {
                        protocolVersion = SupportedProtocolVersion,
                        clientCapabilities = new
                        {
                            fs = new
                            {
                                readTextFile = true,
                                writeTextFile = request.ExecutionMode != AgentExecutionMode.PlanOnly,
                            },
                            terminal = false,
                        },
                        clientInfo = new
                        {
                            name = "peonyai",
                            title = "Peony AI",
                            version = "0.1.0",
                        },
                    }).ConfigureAwait(false);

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
                    _ = await SendAcpRequestAsync(
                        "session/resume",
                        new
                        {
                            sessionId = request.ExternalSessionId,
                            cwd = request.FolderPath,
                            mcpServers = Array.Empty<object>(),
                        }).ConfigureAwait(false);
                    activeSessionId = request.ExternalSessionId;
                }
                else if (!string.IsNullOrWhiteSpace(request.ExternalSessionId) && supportsLoadSession)
                {
                    _ = await SendAcpRequestAsync(
                        "session/load",
                        new
                        {
                            sessionId = request.ExternalSessionId,
                            cwd = request.FolderPath,
                            mcpServers = Array.Empty<object>(),
                        }).ConfigureAwait(false);
                    activeSessionId = request.ExternalSessionId;
                }
                else
                {
                    JsonElement newSessionResult = await SendAcpRequestAsync(
                        "session/new",
                        new
                        {
                            cwd = request.FolderPath,
                            mcpServers = Array.Empty<object>(),
                        }).ConfigureAwait(false);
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

                JsonElement promptResult = await SendAcpRequestAsync(
                    "session/prompt",
                    new
                    {
                        sessionId = activeSessionId,
                        prompt = new object[]
                        {
                            new { type = "text", text = request.Prompt },
                        },
                    }).ConfigureAwait(false);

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
        }
        catch (OperationCanceledException) when (cancellationToken.IsCancellationRequested)
        {
            writer.TryWrite(new RunFailedEvent("cancelled", "ACP execution was cancelled."));
        }
        catch (OperationCanceledException)
        {
            writer.TryWrite(new RunFailedEvent("dependency_interrupted", "An ACP dependency interrupted the operation."));
        }
        catch (Exception ex)
        {
            string stderr = session?.GetStandardErrorSnapshot() ?? string.Empty;
            string details = !string.IsNullOrWhiteSpace(stderr) ? $"{ex.Message} ({stderr})" : ex.Message;
            writer.TryWrite(new RunFailedEvent("acp_error", details));
        }
        finally
        {
            writer.TryComplete();
        }
    }

    private async Task HandlePermissionRequestAsync(
        AcpPermissionPrompt prompt,
        AgentRunRequest request,
        ChannelWriter<AgentRunEvent> writer,
        IStdioJsonRpcClient rpcClient,
        CancellationToken cancellationToken)
    {
        try
        {
            ApprovalRequest approval = new(
                Guid.CreateVersion7(),
                request.TaskId,
                prompt.ActionTitle,
                prompt.Summary,
                prompt.ToolCallId);
            ApprovalDecision decision = await this._approvalPolicy.EvaluateAsync(
                request.ExecutionMode,
                approval,
                req => writer.TryWrite(new ApprovalRequiredEvent(req.ApprovalId, req.Title, req.Description, req.Preview)
                {
                    SingleUse = request.RequiresSingleUseApprovals,
                }),
                cancellationToken).ConfigureAwait(false);

            string? selectedOptionId = SelectPermissionOption(prompt.Options, decision.Action, request.RequiresSingleUseApprovals);
            object outcome = selectedOptionId is not null
                ? new { outcome = "selected", optionId = selectedOptionId }
                : new { outcome = "cancelled" };

            await rpcClient.SendResponseAsync(
                prompt.RpcRequestId,
                new { outcome },
                cancellationToken).ConfigureAwait(false);
        }
        catch (OperationCanceledException)
        {
            try
            {
                await rpcClient.SendResponseAsync(
                    prompt.RpcRequestId,
                    new { outcome = new { outcome = "cancelled" } },
                    CancellationToken.None).ConfigureAwait(false);
            }
            catch (Exception)
            {
                // Process already closing.
            }
        }
    }

    private async Task HandleClientRequestAsync(
        JsonElement requestId,
        string method,
        JsonElement? parameters,
        AgentRunRequest request,
        ChannelWriter<AgentRunEvent> writer,
        IStdioJsonRpcClient rpcClient,
        CancellationToken cancellationToken)
    {
        try
        {
            if (string.Equals(method, "fs/read_text_file", StringComparison.Ordinal) && parameters is JsonElement readParams)
            {
                string? rawPath = readParams.TryGetProperty("path", out JsonElement pathProp) ? pathProp.GetString() : null;
                if (string.IsNullOrWhiteSpace(rawPath) || !this.TryResolveSafePath(request.FolderPath, rawPath, out string fullPath))
                {
                    await rpcClient.SendErrorResponseAsync(requestId, -32602, "Requested path is outside the authorized workspace folder.", cancellationToken).ConfigureAwait(false);
                    return;
                }

                if (!File.Exists(fullPath))
                {
                    await rpcClient.SendErrorResponseAsync(requestId, -32002, $"File not found: {rawPath}", cancellationToken).ConfigureAwait(false);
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

                await rpcClient.SendResponseAsync(requestId, new { content }, cancellationToken).ConfigureAwait(false);
                return;
            }

            if (string.Equals(method, "fs/write_text_file", StringComparison.Ordinal) && parameters is JsonElement writeParams)
            {
                if (request.ExecutionMode == AgentExecutionMode.PlanOnly)
                {
                    await rpcClient.SendErrorResponseAsync(requestId, -32600, "File writes are disabled in PlanOnly mode.", cancellationToken).ConfigureAwait(false);
                    return;
                }

                string? rawPath = writeParams.TryGetProperty("path", out JsonElement pathProp) ? pathProp.GetString() : null;
                string content = writeParams.TryGetProperty("content", out JsonElement contentProp) ? contentProp.GetString() ?? string.Empty : string.Empty;
                if (string.IsNullOrWhiteSpace(rawPath) || !this.TryResolveSafePath(request.FolderPath, rawPath, out string fullPath))
                {
                    await rpcClient.SendErrorResponseAsync(requestId, -32602, "Requested path is outside the authorized workspace folder.", cancellationToken).ConfigureAwait(false);
                    return;
                }

                string relativePath = Path.GetRelativePath(request.FolderPath, fullPath);
                FileChangeRecord change = await this._fileGuard.WriteTextFileAsync(
                    request.TaskId,
                    request.FolderPath,
                    relativePath,
                    content,
                    cancellationToken).ConfigureAwait(false);

                writer.TryWrite(new FileChangedEvent(change));
                writer.TryWrite(new ArtifactProducedEvent(new ArtifactInfo(
                    $"acp-file-{Guid.CreateVersion7():N}",
                    Path.GetFileName(fullPath),
                    change.RelativePath,
                    ArtifactType.File)));

                await rpcClient.SendResponseAsync(requestId, new { }, cancellationToken).ConfigureAwait(false);
                return;
            }

            await rpcClient.SendErrorResponseAsync(requestId, -32601, $"Unsupported ACP client method '{method}'.", cancellationToken).ConfigureAwait(false);
        }
        catch (Exception ex)
        {
            await rpcClient.SendErrorResponseAsync(requestId, -32603, ex.Message, cancellationToken).ConfigureAwait(false);
        }
    }

    private bool TryResolveSafePath(string rootFolder, string candidatePath, out string fullPath)
    {
        try
        {
            fullPath = this._fileGuard.ResolveSafePath(rootFolder, candidatePath);
            return true;
        }
        catch (Exception)
        {
            fullPath = string.Empty;
            return false;
        }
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

            case "tool_call":
            case "tool_call_update":
            {
                string? toolCallId = update.TryGetProperty("toolCallId", out JsonElement idProp) && idProp.ValueKind == JsonValueKind.String
                    ? idProp.GetString()
                    : null;
                string title = update.TryGetProperty("title", out JsonElement titleProp) && !string.IsNullOrWhiteSpace(titleProp.GetString())
                    ? titleProp.GetString()!
                    : update.TryGetProperty("name", out JsonElement nameProp) && !string.IsNullOrWhiteSpace(nameProp.GetString())
                        ? nameProp.GetString()!
                        : updateType == "tool_call" ? "ACP 工具调用" : string.Empty;
                string? status = update.TryGetProperty("status", out JsonElement statusProp) && statusProp.ValueKind == JsonValueKind.String
                    ? statusProp.GetString()
                    : updateType == "tool_call" ? "pending" : null;
                if (status is null && updateType == "tool_call_update")
                {
                    return [];
                }

                string? toolStatus = status is "pending" or "in_progress" or "completed" or "failed" ? status : null;
                return [new StepUpdatedEvent($"acp-tool-{toolCallId ?? "tool"}", title, null, status is "completed" or "failed")
                {
                    ToolStatus = string.IsNullOrWhiteSpace(toolCallId) ? null : toolStatus,
                }];
            }

            case "plan":
            {
                if (!update.TryGetProperty("entries", out JsonElement entriesProp) || entriesProp.ValueKind != JsonValueKind.Array)
                {
                    return [];
                }

                List<RunTodoItem> items = [];
                foreach (JsonElement entry in entriesProp.EnumerateArray().Take(50))
                {
                    if (entry.ValueKind != JsonValueKind.Object)
                    {
                        continue;
                    }

                    string? content = entry.TryGetProperty("content", out JsonElement cProp) && cProp.ValueKind == JsonValueKind.String ? cProp.GetString()?.Trim() : null;
                    string? status = entry.TryGetProperty("status", out JsonElement sProp) && sProp.ValueKind == JsonValueKind.String ? sProp.GetString() : null;
                    if (!string.IsNullOrWhiteSpace(content))
                    {
                        items.Add(new(content[..Math.Min(content.Length, 500)], status is "completed" or "in_progress" ? status : "pending"));
                    }
                }

                return [new RunTodoUpdatedEvent(items)];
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
                    string? behavior = opt.TryGetProperty("kind", out JsonElement behaviorProp) ? behaviorProp.GetString() : null;
                    if (!string.IsNullOrWhiteSpace(optionId) && !string.IsNullOrWhiteSpace(behavior))
                    {
                        options.Add(new AcpPermissionOption(optionId, name ?? optionId, behavior));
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
