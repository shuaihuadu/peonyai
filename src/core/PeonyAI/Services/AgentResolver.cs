// Copyright (c) ShuaiHua Du. All rights reserved.

namespace PeonyAI;

/// <summary>解析业务智能体标识，选择执行实例与默认模型。</summary>
/// <param name="agents">自定义智能体仓储。</param>
/// <param name="registry">运行时注册表。</param>
/// <param name="peonyFactory">Peony 执行实例工厂。</param>
public sealed class AgentResolver(
    IUserDefinedAgentRepository agents,
    AgentRegistry registry,
    PeonyAgentFactory peonyFactory)
{
    /// <summary>选择自定义 Peony 实例或已注册的运行时。</summary>
    /// <param name="agentId">业务智能体标识。</param>
    /// <param name="cancellationToken">取消令牌。</param>
    /// <returns>执行实例及默认模型；未注册的标识回退到默认 Peony。</returns>
    public async Task<(IAgentAdapter? Adapter, string? ModelProviderId, string? ModelId)> ResolveAsync(
        string agentId, CancellationToken cancellationToken = default)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(agentId);
        IReadOnlyList<UserDefinedAgent> definitions = await agents.ListUserDefinedAgentsAsync(cancellationToken).ConfigureAwait(false);
        UserDefinedAgent? definition = definitions.FirstOrDefault(agent =>
            string.Equals(agent.Id, agentId, StringComparison.OrdinalIgnoreCase));
        if (definition is not null)
        {
            return (peonyFactory.Create(definition), definition.ModelProviderId, definition.ModelId);
        }

        IAgentAdapter? adapter = registry.FindById(agentId) ?? registry.FindById("peony");
        if (adapter?.Descriptor.Id != "peony")
        {
            return (adapter, null, null);
        }

        definition = definitions.FirstOrDefault(agent => string.Equals(agent.Id, "peony-agent", StringComparison.OrdinalIgnoreCase))
            ?? throw new InvalidOperationException("The default Peony definition is missing. Run PeonyAI.Migrator before starting the API.");
        return (peonyFactory.Create(definition), definition.ModelProviderId, definition.ModelId);
    }
}
