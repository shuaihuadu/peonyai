// Copyright (c) ShuaiHua Du. All rights reserved.

using System.Runtime.CompilerServices;
using PeonyAI.Abstractions.Agents;
using PeonyAI.Abstractions.Approvals;
using PeonyAI.Abstractions.Processes;
using PeonyAI.AgentClientProtocol;

namespace PeonyAI.Antigravity;

/// <summary>
/// Google Antigravity 本机智能体运行时适配器，通过官方 <c>agy acp</c> 协议提供流式对话、工具调用与双向权限审批。
/// </summary>
public sealed class AntigravityAgentAdapter : IAgentAdapter
{
    private static readonly AgentDescriptor descriptorInstance = new(
        "antigravity",
        "Google Antigravity",
        "Google Antigravity CLI（agy acp）本机运行时",
        AgentKind.External,
        "#0284c7",
        new AgentCapabilities(true, true, true, false));

    private readonly AcpAgentAdapter _acpAdapter;

    /// <summary>
    /// 初始化 <see cref="AntigravityAgentAdapter"/> 实例。
    /// </summary>
    /// <param name="approvalBroker">统一权限审批协调器。</param>
    public AntigravityAgentAdapter(IApprovalBroker approvalBroker)
    {
        ArgumentNullException.ThrowIfNull(approvalBroker);
        AcpAgentOptions options = new(
            Id: descriptorInstance.Id,
            Name: descriptorInstance.DisplayName,
            Description: descriptorInstance.Description,
            AccentColor: descriptorInstance.AccentColor,
            Command: "agy",
            Arguments: ["acp"]);
        this._acpAdapter = new AcpAgentAdapter(approvalBroker, options);
    }

    /// <inheritdoc />
    public AgentDescriptor Descriptor => descriptorInstance;

    /// <inheritdoc />
    public Task<AgentAvailability> CheckAvailabilityAsync(CancellationToken cancellationToken = default)
    {
        return ExternalCliProcessRunner.ProbeAsync(
            "agy",
            "--version",
            "安装 Google Antigravity CLI（`agy`）后即可启用此运行时。",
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
            yield return new RunFailedEvent("runtime_unavailable", availability.Message ?? "Google Antigravity CLI (`agy`) is not installed.");
            yield break;
        }

        await foreach (AgentRunEvent evt in this._acpAdapter.RunAsync(request, cancellationToken).ConfigureAwait(false))
        {
            yield return evt;
        }
    }
}
