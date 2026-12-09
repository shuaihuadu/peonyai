// Copyright (c) ShuaiHua Du. All rights reserved.

namespace PeonyAI.Storage;

/// <summary>自定义声明式智能体定义仓储契约。</summary>
public interface ICustomAgentRepository
{
    /// <inheritdoc cref="PeonySqliteStore.ListCustomAgentsAsync" />
    Task<IReadOnlyList<CustomAgentDefinition>> ListCustomAgentsAsync(CancellationToken cancellationToken = default);

    /// <inheritdoc cref="PeonySqliteStore.UpsertCustomAgentAsync" />
    Task<CustomAgentDefinition> UpsertCustomAgentAsync(CustomAgentDefinition definition, CancellationToken cancellationToken = default);

    /// <inheritdoc cref="PeonySqliteStore.DeleteCustomAgentAsync" />
    Task<bool> DeleteCustomAgentAsync(string agentId, CancellationToken cancellationToken = default);
}
