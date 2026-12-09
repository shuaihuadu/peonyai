// Copyright (c) ShuaiHua Du. All rights reserved.

namespace PeonyAI.Abstractions.Approvals;

/// <summary>
/// 默认审批策略：在只读规划模式下拒绝、在自动模式下放行、在确认模式下委托给 <see cref="IApprovalBroker"/>（无代理时默认安全拒绝）。
/// </summary>
/// <param name="approvalBroker">可选的异步审批代理。</param>
public sealed class DefaultApprovalPolicy(IApprovalBroker? approvalBroker) : IApprovalPolicy
{
    /// <inheritdoc />
    public async Task<ApprovalDecision> EvaluateAsync(
        ExecutionMode executionMode,
        ApprovalRequest request,
        Action<ApprovalRequest>? onApprovalRequested = null,
        CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(request);

        if (executionMode == ExecutionMode.PlanOnly)
        {
            return new ApprovalDecision(ApprovalAction.Deny, "Denied by PlanOnly execution mode.");
        }

        if (executionMode == ExecutionMode.AutoHandle)
        {
            return new ApprovalDecision(ApprovalAction.AllowOnce);
        }

        if (approvalBroker is null)
        {
            return new ApprovalDecision(ApprovalAction.Deny, "No approval broker is configured.");
        }

        Task<ApprovalDecision> decisionTask = approvalBroker.RequestApprovalAsync(request, cancellationToken);
        onApprovalRequested?.Invoke(request);
        return await decisionTask.ConfigureAwait(false);
    }
}
