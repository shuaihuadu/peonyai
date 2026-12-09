// Copyright (c) ShuaiHua Du. All rights reserved.

namespace PeonyAI;

/// <summary>自定义声明式智能体定义仓储契约。</summary>
public interface ICustomAgentRepository
{
    /// <summary>列出所有自定义智能体定义。</summary>
    /// <param name="cancellationToken">取消令牌。</param>
    /// <returns>自定义智能体列表。</returns>
    Task<IReadOnlyList<CustomAgentDefinition>> ListCustomAgentsAsync(CancellationToken cancellationToken = default);

    /// <summary>新增或更新自定义智能体定义。</summary>
    /// <param name="definition">自定义智能体定义。</param>
    /// <param name="cancellationToken">取消令牌。</param>
    /// <returns>保存后的定义。</returns>
    Task<CustomAgentDefinition> UpsertCustomAgentAsync(CustomAgentDefinition definition, CancellationToken cancellationToken = default);

    /// <summary>删除指定自定义智能体。</summary>
    /// <param name="agentId">智能体标识。</param>
    /// <param name="cancellationToken">取消令牌。</param>
    /// <returns>是否删除了记录。</returns>
    Task<bool> DeleteCustomAgentAsync(string agentId, CancellationToken cancellationToken = default);
}
