// Copyright (c) ShuaiHua Du. All rights reserved.

namespace PeonyAI.Abstractions.Agents;

/// <summary>
/// 描述已注册智能体的静态元数据。
/// </summary>
/// <param name="Id">获取智能体唯一标识。</param>
/// <param name="DisplayName">获取面向用户的展示名称。</param>
/// <param name="Description">获取智能体简介。</param>
/// <param name="Origin">获取智能体来源。</param>
/// <param name="AccentColor">获取界面标识配色。</param>
/// <param name="Capabilities">获取智能体能力集合。</param>
public sealed record AgentDescriptor(
    string Id,
    string DisplayName,
    string Description,
    AgentOrigin Origin,
    string AccentColor,
    AgentCapabilities Capabilities);
