// Copyright (c) ShuaiHua Du. All rights reserved.

namespace PeonyAI.Abstractions.Approvals;

/// <summary>
/// 统一根据任务执行模式与审批代理决定敏感操作是否允许执行的策略接口。
/// </summary>
public interface IApprovalPolicy
{
    /// <summary>
    /// 评估一次敏感操作请求并返回审批决策。
    /// </summary>
    /// <param name="executionMode">当前任务的执行模式。</param>
    /// <param name="request">审批请求详情。</param>
    /// <param name="onApprovalRequested">在进入挂起等待前触发的回调（用于发射 <see cref="ApprovalRequiredEvent"/>）。</param>
    /// <param name="cancellationToken">取消令牌。</param>
    /// <returns>审批决策结果。</returns>
    Task<ApprovalDecision> EvaluateAsync(
        ExecutionMode executionMode,
        ApprovalRequest request,
        Action<ApprovalRequest>? onApprovalRequested = null,
        CancellationToken cancellationToken = default);
}
