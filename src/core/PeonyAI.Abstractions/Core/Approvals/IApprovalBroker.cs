// Copyright (c) ShuaiHua Du. All rights reserved.

namespace PeonyAI;

/// <summary>
/// 协调智能体执行挂起与前端用户确认之间的异步审批代理。
/// </summary>
public interface IApprovalBroker
{
    /// <summary>
    /// 提交确认请求并挂起等待用户决策。
    /// </summary>
    /// <param name="request">确认请求详情。</param>
    /// <param name="cancellationToken">取消令牌。</param>
    /// <returns>用户的确认决策。</returns>
    /// <remarks>取消时停止等待，之后不能再为该请求提交决定。</remarks>
    Task<ApprovalDecision> RequestApprovalAsync(ApprovalRequest request, CancellationToken cancellationToken = default);

    /// <summary>
    /// 提交用户决策以唤醒等待中的确认请求。
    /// </summary>
    /// <param name="approvalId">审批唯一标识。</param>
    /// <param name="decision">用户决策结果。</param>
    /// <returns>决定已被接受时返回 <see langword="true"/>；请求不存在、已处理或已取消时返回 <see langword="false"/>。</returns>
    bool SubmitDecision(Guid approvalId, ApprovalDecision decision);
}
