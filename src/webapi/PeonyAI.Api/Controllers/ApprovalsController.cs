// Copyright (c) ShuaiHua Du. All rights reserved.

namespace PeonyAI.Controllers;

/// <summary>人工审批接口。</summary>
/// <param name="broker">审批服务。</param>
[ApiController]
[Route("api/approvals")]
public sealed class ApprovalsController(IApprovalBroker broker) : ControllerBase
{
    /// <summary>提交审批决定。</summary>
    /// <param name="approvalId">审批标识。</param>
    /// <param name="decision">审批决定。</param>
    /// <returns>审批处理结果。</returns>
    [HttpPost("{approvalId:guid}")]
    public IActionResult Submit(Guid approvalId, [FromBody] ApprovalDecision decision) =>
        broker.SubmitDecision(approvalId, decision) ? this.Ok(new { resolved = true }) : this.NotFound();
}
