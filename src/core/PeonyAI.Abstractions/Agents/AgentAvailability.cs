// Copyright (c) ShuaiHua Du. All rights reserved.

namespace PeonyAI.Abstractions.Agents;

/// <summary>
/// 表示智能体运行时在本机的可用性探测结果。
/// </summary>
/// <param name="IsAvailable">获取当前运行时是否可用。</param>
/// <param name="Version">获取检测到的版本信息。</param>
/// <param name="Message">获取状态说明或缺失安装指引。</param>
public sealed record AgentAvailability(
    bool IsAvailable,
    string? Version = null,
    string? Message = null);
