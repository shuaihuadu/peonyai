// Copyright (c) ShuaiHua Du. All rights reserved.

namespace PeonyAI.Services;

/// <summary>工作空间可用智能体目录。</summary>
/// <param name="Adapters">运行时状态。</param>
/// <param name="CustomAgents">自定义智能体。</param>
public sealed record AgentCatalog(IReadOnlyList<RegisteredAgentStatus> Adapters, IReadOnlyList<CustomAgentDefinition> CustomAgents);
