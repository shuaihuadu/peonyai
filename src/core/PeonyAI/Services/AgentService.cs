// Copyright (c) ShuaiHua Du. All rights reserved.

namespace PeonyAI;

/// <summary>智能体目录与自定义智能体管理。</summary>
/// <param name="store">工作空间存储。</param>
/// <param name="registry">运行时注册表。</param>
/// <param name="installer">运行时安装服务。</param>
public sealed class AgentService(IWorkspaceStore store, AgentRegistry registry, AgentRuntimeInstaller installer)
{
    /// <summary>读取智能体目录。</summary>
    /// <param name="ct">取消令牌。</param>
    /// <returns>运行时和自定义智能体。</returns>
    public async Task<AgentCatalog> GetCatalogAsync(CancellationToken ct)
    {
        IReadOnlyList<AgentRegisterStatus> adapters = await registry.GetStatusesAsync(ct).ConfigureAwait(false);
        IReadOnlyList<CustomAgentDefinition> customAgents = await store.ListCustomAgentsAsync(ct).ConfigureAwait(false);
        return new AgentCatalog(adapters, customAgents);
    }

    /// <summary>检查运行时更新。</summary>
    /// <param name="ct">取消令牌。</param>
    /// <returns>各运行时的更新信息。</returns>
    public async Task<IReadOnlyDictionary<string, IIntegratedAgentUpdateCheckResult>> CheckUpdatesAsync(CancellationToken ct)
    {
        IReadOnlyList<AgentRegisterStatus> adapters = await registry.GetStatusesAsync(ct).ConfigureAwait(false);
        return await installer.CheckUpdatesAsync(adapters, ct).ConfigureAwait(false);
    }

    /// <summary>安装最新运行时。</summary>
    /// <param name="id">运行时标识。</param>
    /// <param name="ct">取消令牌。</param>
    /// <returns>安装结果。</returns>
    public Task<IntegratedAgentInstallResult> InstallAsync(string id, CancellationToken ct) => installer.InstallLatestAsync(id, ct);

    /// <summary>创建自定义智能体。</summary>
    /// <param name="definition">智能体定义。</param>
    /// <param name="ct">取消令牌。</param>
    /// <returns>保存后的智能体。</returns>
    public Task<CustomAgentDefinition> CreateCustomAsync(CustomAgentDefinition definition, CancellationToken ct)
    {
        CustomAgentDefinition normalized = string.IsNullOrWhiteSpace(definition.Id)
            ? definition with { Id = $"custom-{Guid.CreateVersion7():N}" }
            : definition;
        return store.UpsertCustomAgentAsync(normalized, ct);
    }

    /// <summary>更新自定义智能体。</summary>
    /// <param name="id">智能体标识。</param>
    /// <param name="definition">智能体定义。</param>
    /// <param name="ct">取消令牌。</param>
    /// <returns>保存后的智能体。</returns>
    public Task<CustomAgentDefinition> UpdateCustomAsync(string id, CustomAgentDefinition definition, CancellationToken ct) =>
        store.UpsertCustomAgentAsync(definition with { Id = id }, ct);

    /// <summary>删除自定义智能体。</summary>
    /// <param name="id">智能体标识。</param>
    /// <param name="ct">取消令牌。</param>
    /// <returns>是否已删除。</returns>
    public Task<bool> DeleteCustomAsync(string id, CancellationToken ct) => store.DeleteCustomAgentAsync(id, ct);
}
