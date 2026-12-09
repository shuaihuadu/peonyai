// Copyright (c) ShuaiHua Du. All rights reserved.

namespace PeonyAI;

/// <summary>工作空间可用智能体目录。</summary>
/// <param name="Adapters">运行时状态。</param>
/// <param name="UserDefinedAgents">用户自定义智能体列表。</param>
public sealed record AgentCatalog(IReadOnlyList<AgentRegisterStatus> Adapters, IReadOnlyList<UserDefinedAgent> UserDefinedAgents);
