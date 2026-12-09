// Copyright (c) ShuaiHua Du. All rights reserved.

namespace PeonyAI;

/// <summary>用户自定义智能体仓储契约。</summary>
public interface IUserDefinedAgentRepository
{
    /// <summary>列出所有用户自定义智能体。</summary>
    /// <param name="cancellationToken">取消令牌。</param>
    /// <returns>用户自定义智能体列表。</returns>
    Task<IReadOnlyList<UserDefinedAgent>> ListUserDefinedAgentsAsync(CancellationToken cancellationToken = default);

    /// <summary>新增或更新用户自定义智能体。</summary>
    /// <param name="agent">用户自定义智能体定义。</param>
    /// <param name="cancellationToken">取消令牌。</param>
    /// <returns>保存后的定义。</returns>
    Task<UserDefinedAgent> UpsertUserDefinedAgentAsync(UserDefinedAgent agent, CancellationToken cancellationToken = default);

    /// <summary>删除指定用户自定义智能体。</summary>
    /// <param name="agentId">智能体标识。</param>
    /// <param name="cancellationToken">取消令牌。</param>
    /// <returns>是否删除了记录。</returns>
    Task<bool> DeleteUserDefinedAgentAsync(string agentId, CancellationToken cancellationToken = default);
}
