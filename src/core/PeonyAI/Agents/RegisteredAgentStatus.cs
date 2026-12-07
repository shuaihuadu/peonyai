// Copyright (c) ShuaiHua Du. All rights reserved.

using PeonyAI.Abstractions.Agents;

namespace PeonyAI.Agents;

/// <summary>
/// 描述已注册智能体及其本机可用状态。
/// </summary>
/// <param name="Descriptor">获取智能体静态描述。</param>
/// <param name="Availability">获取本机可用性探测结果。</param>
public sealed record RegisteredAgentStatus(
    AgentDescriptor Descriptor,
    AgentAvailability Availability);
