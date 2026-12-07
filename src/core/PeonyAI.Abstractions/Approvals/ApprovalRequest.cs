// Copyright (c) ShuaiHua Du. All rights reserved.

namespace PeonyAI.Abstractions.Approvals;

/// <summary>
/// 表示需要用户确认的高风险操作请求。
/// </summary>
/// <param name="ApprovalId">获取审批唯一标识。</param>
/// <param name="TaskId">获取所属任务标识。</param>
/// <param name="Title">获取确认标题。</param>
/// <param name="Description">获取确认详细说明。</param>
/// <param name="Preview">获取待执行操作的预览文本。</param>
public sealed record ApprovalRequest(
    Guid ApprovalId,
    Guid TaskId,
    string Title,
    string Description,
    string Preview);
