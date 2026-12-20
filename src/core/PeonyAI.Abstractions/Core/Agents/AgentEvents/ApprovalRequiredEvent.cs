// Copyright (c) ShuaiHua Du. All rights reserved.

namespace PeonyAI;

/// <summary>
/// 表示需要用户确认才能继续执行的审批事件。
/// </summary>
/// <param name="ApprovalId">获取审批请求标识。</param>
/// <param name="Title">获取确认卡片标题。</param>
/// <param name="Description">获取确认操作说明。</param>
/// <param name="Preview">获取待执行操作的预览文本。</param>
public sealed record ApprovalRequiredEvent(Guid ApprovalId, string Title, string Description, string Preview) : AgentRunEvent
{
    /// <summary>获取一个值，指示此请求是否仅允许用户确认当前调用。</summary>
    public bool SingleUse { get; init; }
}
