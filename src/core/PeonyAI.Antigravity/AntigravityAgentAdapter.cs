// Copyright (c) ShuaiHua Du. All rights reserved.

using System.Runtime.CompilerServices;
using PeonyAI.Abstractions.Agents;
using PeonyAI.Abstractions.Processes;

namespace PeonyAI.Antigravity;

/// <summary>
/// Google Antigravity 本机智能体运行时适配器。
/// </summary>
public sealed class AntigravityAgentAdapter : IAgentAdapter
{
    private static readonly AgentDescriptor descriptorInstance = new(
        "antigravity",
        "Google Antigravity",
        "Google Antigravity 本机运行时",
        AgentKind.External,
        "#0284c7",
        new AgentCapabilities(true, true, true, false));

    /// <inheritdoc />
    public AgentDescriptor Descriptor => descriptorInstance;

    /// <inheritdoc />
    public Task<AgentAvailability> CheckAvailabilityAsync(CancellationToken cancellationToken = default)
    {
        return ExternalCliProcessRunner.ProbeAsync(
            "antigravity",
            "--version",
            "Install Google Antigravity CLI (`antigravity`) to enable this runtime.",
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
            yield return new RunFailedEvent("runtime_unavailable", availability.Message ?? "Google Antigravity CLI is not installed.");
            yield break;
        }

        yield return new StepUpdatedEvent("antigravity-init", "已检测到本机 Google Antigravity", $"Working directory: {request.FolderPath}", true);
        yield return new RunFailedEvent("protocol_pending", "Google Antigravity does not expose a public non-interactive CLI/ACP protocol yet.");
    }
}
