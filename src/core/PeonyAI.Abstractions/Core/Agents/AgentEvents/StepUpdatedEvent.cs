// Copyright (c) ShuaiHua Du. All rights reserved.

namespace PeonyAI;

/// <summary>
/// 表示任务执行步骤的更新事件。
/// </summary>
/// <param name="StepId">获取步骤唯一标识。</param>
/// <param name="Summary">获取步骤摘要说明。</param>
/// <param name="Detail">获取可展开的详细说明。</param>
/// <param name="Completed">获取该步骤是否已完成。</param>
public sealed record StepUpdatedEvent(string StepId, string Summary, string? Detail, bool Completed) : AgentRunEvent
{
    /// <summary>
    /// 获取工具状态：pending、in_progress、completed 或 failed；未识别为工具步骤时为空。
    /// </summary>
    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
    public string? ToolStatus { get; init; }
}
