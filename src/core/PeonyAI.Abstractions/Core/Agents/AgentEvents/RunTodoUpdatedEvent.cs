// Copyright (c) ShuaiHua Du. All rights reserved.

namespace PeonyAI;

/// <summary>
/// 表示本轮待办的完整快照。
/// </summary>
/// <param name="Items">按展示顺序排列的待办条目；空列表清除上一版。</param>
public sealed record RunTodoUpdatedEvent(IReadOnlyList<RunTodoItem> Items) : AgentRunEvent;
