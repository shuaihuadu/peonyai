// Copyright (c) ShuaiHua Du. All rights reserved.

namespace PeonyAI.Abstractions.Agents;

/// <summary>
/// 表示本轮任务执行完成的事件。
/// </summary>
/// <param name="Summary">获取完成摘要。</param>
public sealed record RunCompletedEvent(string? Summary = null) : AgentRunEvent;
