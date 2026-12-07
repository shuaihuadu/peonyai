// Copyright (c) ShuaiHua Du. All rights reserved.

using System.Runtime.CompilerServices;
using System.Text;
using PeonyAI.Abstractions.Agents;
using PeonyAI.Abstractions.Processes;

namespace PeonyAI.GithubCopilot;

/// <summary>
/// GitHub Copilot 本机智能体运行时适配器，通过本机 `copilot` CLI 非交互流式执行（后续可平滑切换到 GitHub.Copilot.SDK）。
/// </summary>
public sealed class GithubCopilotAgentAdapter : IAgentAdapter
{
    private static readonly AgentDescriptor descriptorInstance = new(
        "github-copilot",
        "GitHub Copilot",
        "GitHub Copilot 本机运行时",
        AgentKind.External,
        "#0f8a5f",
        new AgentCapabilities(true, true, true, false));

    /// <inheritdoc />
    public AgentDescriptor Descriptor => descriptorInstance;

    /// <inheritdoc />
    public Task<AgentAvailability> CheckAvailabilityAsync(CancellationToken cancellationToken = default)
    {
        return ExternalCliProcessRunner.ProbeAsync(
            "copilot",
            "--version",
            "Install GitHub Copilot CLI (`copilot`) to enable this runtime.",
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
            yield return new RunFailedEvent("runtime_unavailable", availability.Message ?? "GitHub Copilot CLI is not installed.");
            yield break;
        }

        List<string> args = ["-p", request.Prompt];
        yield return new StepUpdatedEvent("copilot-start", "已启动本机 GitHub Copilot", $"Working directory: {request.FolderPath}", true);

        StringBuilder stderr = new();
        bool receivedText = false;

        await foreach (string line in ExternalCliProcessRunner.StreamLinesAsync("copilot", args, request.FolderPath, stderr, cancellationToken).ConfigureAwait(false))
        {
            receivedText = true;
            yield return new TextDeltaEvent(line + "\n");
        }

        if (!receivedText && stderr.Length > 0)
        {
            yield return new RunFailedEvent("copilot_cli_error", stderr.ToString().Trim());
            yield break;
        }

        yield return new RunCompletedEvent("Completed");
    }
}
