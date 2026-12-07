// Copyright (c) ShuaiHua Du. All rights reserved.

namespace PeonyAI.Abstractions.Approvals;

/// <summary>
/// 表示用户对操作确认卡片做出的决定。
/// </summary>
public enum ApprovalAction
{
    /// <summary>
    /// 仅本次允许执行。
    /// </summary>
    AllowOnce = 0,

    /// <summary>
    /// 本次任务后续同类操作自动放行。
    /// </summary>
    AllowSession = 1,

    /// <summary>
    /// 拒绝执行该操作。
    /// </summary>
    Deny = 2,
}
