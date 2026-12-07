// Copyright (c) ShuaiHua Du. All rights reserved.

using PeonyAI.Abstractions.Agents;

namespace PeonyAI.Agents;

/// <summary>
/// 汇总并管理所有已注册的内置与外部智能体适配器。
/// </summary>
/// <param name="adapters">通过依赖注入注册的所有智能体适配器。</param>
public sealed class AgentRegistry(IEnumerable<IAgentAdapter> adapters)
{
    private readonly Dictionary<string, IAgentAdapter> _adapterMap = adapters.ToDictionary(
        static adapter => adapter.Descriptor.Id,
        StringComparer.OrdinalIgnoreCase);

    /// <summary>
    /// 获取全部已注册的智能体适配器列表。
    /// </summary>
    /// <returns>按内置优先排序的适配器集合。</returns>
    public IReadOnlyList<IAgentAdapter> ListAdapters()
    {
        return this._adapterMap.Values
            .OrderBy(static adapter => adapter.Descriptor.Kind)
            .ThenBy(static adapter => adapter.Descriptor.DisplayName, StringComparer.OrdinalIgnoreCase)
            .ToList();
    }

    /// <summary>
    /// 按标识查找对应的智能体适配器。
    /// </summary>
    /// <param name="agentId">智能体唯一标识。</param>
    /// <returns>匹配的适配器；不存在时返回 <see langword="null"/>。</returns>
    public IAgentAdapter? FindById(string agentId)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(agentId);
        return this._adapterMap.TryGetValue(agentId, out IAgentAdapter? adapter) ? adapter : null;
    }

    /// <summary>
    /// 并行探测所有已注册智能体在本机的可用状态。
    /// </summary>
    /// <param name="cancellationToken">取消令牌。</param>
    /// <returns>智能体描述与可用状态的汇总列表。</returns>
    public async Task<IReadOnlyList<RegisteredAgentStatus>> GetStatusesAsync(CancellationToken cancellationToken = default)
    {
        IReadOnlyList<IAgentAdapter> ordered = this.ListAdapters();
        Task<RegisteredAgentStatus>[] probeTasks = ordered
            .Select(async adapter =>
            {
                AgentAvailability availability = await adapter.CheckAvailabilityAsync(cancellationToken).ConfigureAwait(false);
                return new RegisteredAgentStatus(adapter.Descriptor, availability);
            })
            .ToArray();

        return await Task.WhenAll(probeTasks).ConfigureAwait(false);
    }
}
