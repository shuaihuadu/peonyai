// Copyright (c) ShuaiHua Du. All rights reserved.

namespace PeonyAI.Abstractions.Agents;

/// <summary>
/// 表示助手回复文本的流式增量事件。
/// </summary>
/// <param name="Delta">获取本次新增的文本片段。</param>
public sealed record TextDeltaEvent(string Delta) : AgentRunEvent;
