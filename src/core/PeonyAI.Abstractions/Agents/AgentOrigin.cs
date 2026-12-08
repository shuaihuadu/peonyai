// Copyright (c) ShuaiHua Du. All rights reserved.

namespace PeonyAI.Abstractions.Agents;

/// <summary>
/// 表示智能体的来源。
/// </summary>
public enum AgentOrigin
{
    /// <summary>
    /// 内置智能体（基于 Microsoft Agent Framework）。
    /// </summary>
    Builtin = 0,

    /// <summary>
    /// 本机外部智能体运行时（如 Codex、Claude Code、GitHub Copilot 等）。
    /// </summary>
    External = 1,
}