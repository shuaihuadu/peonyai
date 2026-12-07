// Copyright (c) ShuaiHua Du. All rights reserved.

namespace PeonyAI.Abstractions.Agents;

/// <summary>
/// 表示已绑定外部智能体会话标识的事件。
/// </summary>
/// <param name="ExternalSessionId">获取外部运行时会话标识。</param>
public sealed record SessionBoundEvent(string ExternalSessionId) : AgentRunEvent;
