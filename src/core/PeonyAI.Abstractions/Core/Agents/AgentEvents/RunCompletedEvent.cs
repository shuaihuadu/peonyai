// Copyright (c) ShuaiHua Du. All rights reserved.

namespace PeonyAI;

/// <summary>
/// 表示本轮任务执行完成的事件。
/// </summary>
/// <param name="Summary">获取完成摘要。</param>
public sealed record RunCompletedEvent(string? Summary = null) : AgentRunEvent
{
    /// <summary>
    /// 获取本轮实际报告或明确选择的模型；未知时为空。
    /// </summary>
    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
    public string? ModelId { get; init; }

    /// <summary>
    /// 获取本轮所有模型调用的 Token 总数；用量不完整时为空。
    /// </summary>
    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
    public long? TotalTokenCount { get; init; }

    /// <summary>
    /// 获取宿主记录的本轮耗时，单位为毫秒；未记录时为空。
    /// </summary>
    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
    public long? DurationMilliseconds { get; init; }
}
