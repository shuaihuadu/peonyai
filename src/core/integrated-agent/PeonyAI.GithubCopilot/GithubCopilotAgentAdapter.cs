// Copyright (c) ShuaiHua Du. All rights reserved.

namespace PeonyAI.GithubCopilot;

/// <summary>
/// GitHub Copilot 本机智能体运行时适配器，基于官方 <c>Microsoft.Copilot.SDK</c> 实现流式输出、会话续跑与权限审批桥接。
/// </summary>
/// <param name="approvalPolicy">统一审批决策策略。</param>
public sealed class GithubCopilotAgentAdapter(IApprovalPolicy approvalPolicy) : IAgentAdapter
{
    private static readonly AgentDescriptor descriptorInstance = new(
        "github-copilot",
        "GitHub Copilot",
        "GitHub Copilot 官方 .NET SDK 运行时",
        AgentOrigin.External,
        "#0f8a5f",
        new AgentCapabilities(true, true, true, false));

    /// <inheritdoc />
    public AgentDescriptor Descriptor => descriptorInstance;

    /// <inheritdoc />
    public async Task<AgentAvailability> CheckAvailabilityAsync(CancellationToken cancellationToken = default)
    {
        using CancellationTokenSource timeout = CancellationTokenSource.CreateLinkedTokenSource(cancellationToken);
        timeout.CancelAfter(TimeSpan.FromSeconds(15));

        try
        {
            await using CopilotClient client = CreateClient();
            await client.StartAsync(timeout.Token).ConfigureAwait(false);
            await client.PingAsync(cancellationToken: timeout.Token).ConfigureAwait(false);
            return new AgentAvailability(true, (await client.GetStatusAsync(timeout.Token).ConfigureAwait(false)).Version);
        }
        catch (OperationCanceledException) when (cancellationToken.IsCancellationRequested)
        {
            throw;
        }
        catch (Exception ex)
        {
            return new AgentAvailability(false, Message: $"Copilot SDK runtime is unavailable: {ex.Message}");
        }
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
            yield return new RunFailedEvent("runtime_unavailable", availability.Message ?? "Copilot SDK runtime is unavailable.");
            yield break;
        }

        Channel<AgentRunEvent> channel = Channel.CreateUnbounded<AgentRunEvent>();
        Task runTask = Task.Run(() => this.RunWithSdkAsync(request, channel.Writer, cancellationToken), CancellationToken.None);

        await foreach (AgentRunEvent evt in channel.Reader.ReadAllAsync(cancellationToken).ConfigureAwait(false))
        {
            yield return evt;
        }

        await runTask.ConfigureAwait(false);
    }

    private async Task RunWithSdkAsync(
        AgentRunRequest request,
        ChannelWriter<AgentRunEvent> writer,
        CancellationToken cancellationToken)
    {
        bool sessionApproved = request.ExecutionMode == AgentExecutionMode.AutoHandle;
        bool terminalEmitted = false;

        async Task<PermissionDecision> HandlePermissionAsync(PermissionRequest permRequest, PermissionInvocation invocation)
        {
            if (request.ExecutionMode == AgentExecutionMode.PlanOnly)
            {
                return new PermissionDecisionReject { Feedback = "Task is running in PlanOnly (read-only) mode." };
            }

            if (sessionApproved)
            {
                return new PermissionDecisionApproved();
            }

            string title = $"GitHub Copilot 请求权限：{permRequest.GetType().Name}";
            string preview = $"session={invocation.SessionId}";
            ApprovalRequest approvalRequest = new(Guid.CreateVersion7(), request.TaskId, title, "GitHub Copilot permission request", preview);
            ApprovalDecision decision = await approvalPolicy.EvaluateAsync(
                request.ExecutionMode,
                approvalRequest,
                req => writer.TryWrite(new ApprovalRequiredEvent(req.ApprovalId, req.Title, "GitHub Copilot 请求执行受控操作，请确认是否放行。", req.Preview)),
                cancellationToken).ConfigureAwait(false);

            if (decision.Action == ApprovalAction.Deny)
            {
                return new PermissionDecisionReject { Feedback = decision.Comment ?? "Denied by user." };
            }

            if (decision.Action == ApprovalAction.AllowSession)
            {
                sessionApproved = true;
                return new PermissionDecisionApproved();
            }

            return new PermissionDecisionApproveOnce();
        }

        try
        {
            await using CopilotClient client = CreateClient(request.FolderPath);
            await client.StartAsync(cancellationToken).ConfigureAwait(false);

            await using CopilotSession session = string.IsNullOrWhiteSpace(request.ExternalSessionId)
                ? await client.CreateSessionAsync(
                    new CreateSessionOptions
                    {
                        WorkingDirectory = request.FolderPath,
                        Events = new() { Streaming = true },
                        Permissions = new() { OnRequest = HandlePermissionAsync },
                    },
                    cancellationToken).ConfigureAwait(false)
                : await client.ResumeSessionAsync(
                    request.ExternalSessionId,
                    new ResumeSessionOptions
                    {
                        WorkingDirectory = request.FolderPath,
                        Events = new() { Streaming = true },
                        Permissions = new() { OnRequest = HandlePermissionAsync },
                    },
                    cancellationToken).ConfigureAwait(false);

            writer.TryWrite(new SessionBoundEvent(session.SessionId));
            writer.TryWrite(new StepUpdatedEvent("copilot-sdk", "已通过官方 SDK 连接 GitHub Copilot", $"Session: {session.SessionId}", true));

            TaskCompletionSource idleSignal = new(TaskCreationOptions.RunContinuationsAsynchronously);
            using IDisposable subDelta = session.On<AssistantMessageDeltaEvent>(evt =>
            {
                if (!string.IsNullOrEmpty(evt.Data?.DeltaContent))
                {
                    writer.TryWrite(new TextDeltaEvent(evt.Data.DeltaContent));
                }
            });
            using IDisposable subTool = session.On<ToolExecutionStartEvent>(evt =>
            {
                string toolName = evt.Data?.ToolName ?? "tool";
                string? callId = evt.Data?.ToolCallId;
                writer.TryWrite(new StepUpdatedEvent($"copilot-tool-{callId ?? Guid.CreateVersion7().ToString("N")}", $"Copilot 调用工具：{toolName}", null, false)
                {
                    ToolStatus = "in_progress",
                });
            });
            using IDisposable subToolComplete = session.On<ToolExecutionCompleteEvent>(evt =>
            {
                if (evt.Data is { ToolCallId: { Length: > 0 } callId, Success: bool success })
                {
                    writer.TryWrite(new StepUpdatedEvent($"copilot-tool-{callId}", string.Empty, null, true)
                    {
                        ToolStatus = success ? "completed" : "failed",
                    });
                }
            });
            using IDisposable subError = session.On<SessionErrorEvent>(evt =>
            {
                terminalEmitted = true;
                writer.TryWrite(new RunFailedEvent("copilot_sdk_error", evt.Data?.Message ?? "Copilot session error."));
                idleSignal.TrySetResult();
            });
            using IDisposable subIdle = session.On<SessionIdleEvent>(_ => idleSignal.TrySetResult());

            await using CancellationTokenRegistration cancelReg = cancellationToken.Register(() => idleSignal.TrySetCanceled(cancellationToken));

            await session.SendAsync(request.Prompt, cancellationToken).ConfigureAwait(false);
            await idleSignal.Task.ConfigureAwait(false);

            if (!terminalEmitted)
            {
                writer.TryWrite(new RunCompletedEvent("Completed"));
            }
        }
        catch (OperationCanceledException) when (cancellationToken.IsCancellationRequested)
        {
            writer.TryWrite(new RunFailedEvent("cancelled", "GitHub Copilot execution was cancelled."));
        }
        catch (OperationCanceledException)
        {
            writer.TryWrite(new RunFailedEvent("dependency_interrupted", "A GitHub Copilot dependency interrupted the operation."));
        }
        catch (Exception ex)
        {
            writer.TryWrite(new RunFailedEvent("copilot_sdk_error", ex.Message));
        }
        finally
        {
            writer.TryComplete();
        }
    }

    private static CopilotClient CreateClient(string? workingDirectory = null)
    {
        return new CopilotClient(new CopilotClientOptions
        {
            Mode = CopilotClientMode.CodingAgent,
            Runtime = RuntimeConnection.ForSpawnedStdio(workingDirectory: workingDirectory),
        });
    }
}
