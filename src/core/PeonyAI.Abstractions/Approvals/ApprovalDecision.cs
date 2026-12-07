// Copyright (c) ShuaiHua Du. All rights reserved.

namespace PeonyAI.Abstractions.Approvals;

/// <summary>
/// 表示用户提交的确认决策结果。
/// </summary>
/// <param name="Action">获取用户选择的确认动作。</param>
/// <param name="Comment">获取可选补充说明。</param>
public sealed record ApprovalDecision(
    ApprovalAction Action,
    string? Comment = null);
