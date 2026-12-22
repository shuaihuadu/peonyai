// Copyright (c) ShuaiHua Du. All rights reserved.

using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Logging.Abstractions;

namespace PeonyAI;

/// <summary>
/// 按执行模式决定是否允许操作或等待用户确认。
/// </summary>
/// <param name="approvalBroker">异步审批代理；为空时拒绝需要用户确认的操作。</param>
/// <param name="logger">记录缺少审批代理导致的拒绝。</param>
/// <remarks>只读规划模式拒绝操作，自动模式允许本次操作，确认模式等待用户决定。</remarks>
public sealed class DefaultApprovalPolicy(IApprovalBroker? approvalBroker, ILogger<DefaultApprovalPolicy> logger) : IApprovalPolicy
{
    /// <summary>
    /// 创建不输出运行日志的默认审批策略。
    /// </summary>
    /// <param name="approvalBroker">异步审批代理；为空时拒绝需要用户确认的操作。</param>
    public DefaultApprovalPolicy(IApprovalBroker? approvalBroker)
        : this(approvalBroker, NullLogger<DefaultApprovalPolicy>.Instance)
    {
    }

    /// <inheritdoc />
    public async Task<ApprovalDecision> EvaluateAsync(
        AgentExecutionMode executionMode,
        ApprovalRequest request,
        Action<ApprovalRequest>? onApprovalRequested = null,
        CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(request);

        if (executionMode == AgentExecutionMode.PlanOnly)
        {
            return new ApprovalDecision(ApprovalAction.Deny, "Denied by PlanOnly execution mode.");
        }

        if (executionMode == AgentExecutionMode.AutoHandle)
        {
            return new ApprovalDecision(ApprovalAction.AllowOnce);
        }

        if (approvalBroker is null)
        {
            logger.LogWarning("Approval was denied for task {TaskId} because no approval broker is configured.", request.TaskId);
            return new ApprovalDecision(ApprovalAction.Deny, "No approval broker is configured.");
        }

        Task<ApprovalDecision> decisionTask = approvalBroker.RequestApprovalAsync(request, cancellationToken);
        onApprovalRequested?.Invoke(request);
        return await decisionTask.ConfigureAwait(false);
    }
}
