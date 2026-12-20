// Copyright (c) ShuaiHua Du. All rights reserved.

namespace PeonyAI;

/// <summary>智能体目录与自定义智能体管理。</summary>
/// <param name="store">工作空间存储。</param>
/// <param name="registry">运行时注册表。</param>
/// <param name="installer">运行时安装服务。</param>
public sealed class AgentService(IUserDefinedAgentRepository store, AgentRegistry registry, AgentRuntimeInstaller installer)
{
    /// <summary>确认迁移宿主已初始化默认 Peony 定义。</summary>
    /// <param name="ct">取消令牌。</param>
    /// <returns>初始化任务。</returns>
    public async Task InitializeAsync(CancellationToken ct = default)
    {
        IReadOnlyList<UserDefinedAgent> agents = await store.ListUserDefinedAgentsAsync(ct).ConfigureAwait(false);
        if (!agents.Any(agent => string.Equals(agent.Id, "peony-agent", StringComparison.OrdinalIgnoreCase)))
        {
            throw new InvalidOperationException("The default Peony definition is missing. Run PeonyAI.Migrator before starting the API.");
        }
    }

    /// <summary>读取智能体目录。</summary>
    /// <param name="ct">取消令牌。</param>
    /// <returns>运行时和自定义智能体。</returns>
    public async Task<AgentCatalog> GetCatalogAsync(CancellationToken ct)
    {
        IReadOnlyList<AgentRegisterStatus> adapters = await registry.GetStatusesAsync(ct).ConfigureAwait(false);
        IReadOnlyList<UserDefinedAgent> userDefinedAgents = await store.ListUserDefinedAgentsAsync(ct).ConfigureAwait(false);
        UserDefinedAgent? definition = userDefinedAgents.FirstOrDefault(agent => agent.Id == "peony-agent");
        return new AgentCatalog(adapters.Select(status => status.Descriptor.Id == "peony" && definition is not null
            ? status with
            {
                Descriptor = status.Descriptor with
                {
                    DisplayName = definition.Name,
                    Description = definition.Description,
                    AccentColor = definition.AccentColor,
                },
            }
            : status).ToArray(), userDefinedAgents);
    }

    /// <summary>检查运行时更新。</summary>
    /// <param name="ct">取消令牌。</param>
    /// <returns>各运行时的更新信息。</returns>
    public async Task<IReadOnlyDictionary<string, IntegratedAgentUpdateCheckResult>> CheckUpdatesAsync(CancellationToken ct)
    {
        IReadOnlyList<AgentRegisterStatus> adapters = await registry.GetStatusesAsync(ct).ConfigureAwait(false);
        return await installer.CheckUpdatesAsync(adapters, ct).ConfigureAwait(false);
    }

    /// <summary>安装最新运行时。</summary>
    /// <param name="id">运行时标识。</param>
    /// <param name="ct">取消令牌。</param>
    /// <returns>安装结果。</returns>
    public Task<IntegratedAgentInstallResult> InstallAsync(string id, CancellationToken ct) => installer.InstallLatestAsync(id, ct);

    /// <summary>创建用户自定义智能体。</summary>
    /// <param name="agent">智能体定义。</param>
    /// <param name="ct">取消令牌。</param>
    /// <returns>保存后的智能体。</returns>
    public Task<UserDefinedAgent> CreateUserDefinedAsync(UserDefinedAgent agent, CancellationToken ct)
    {
        UserDefinedAgent normalized = string.IsNullOrWhiteSpace(agent.Id)
            ? agent with { Id = $"custom-{Guid.CreateVersion7():N}" }
            : agent;
        return this.SaveUserDefinedAsync(normalized, ct);
    }

    /// <summary>更新用户自定义智能体。</summary>
    /// <param name="id">智能体标识。</param>
    /// <param name="agent">智能体定义。</param>
    /// <param name="ct">取消令牌。</param>
    /// <returns>保存后的智能体。</returns>
    public Task<UserDefinedAgent> UpdateUserDefinedAsync(string id, UserDefinedAgent agent, CancellationToken ct) =>
        this.SaveUserDefinedAsync(agent with { Id = id }, ct);

    /// <summary>删除用户自定义智能体。</summary>
    /// <param name="id">智能体标识。</param>
    /// <param name="ct">取消令牌。</param>
    /// <returns>是否已删除。</returns>
    public Task<bool> DeleteUserDefinedAsync(string id, CancellationToken ct) =>
        string.Equals(id, "peony-agent", StringComparison.OrdinalIgnoreCase) ? Task.FromResult(false) : store.DeleteUserDefinedAgentAsync(id, ct);

    private Task<UserDefinedAgent> SaveUserDefinedAsync(UserDefinedAgent agent, CancellationToken ct)
    {
        if (string.IsNullOrWhiteSpace(agent.Name))
        {
            throw new OperationValidationException(PeonyErrors.AgentNameRequired, "The agent name is required.", nameof(agent));
        }

        return store.UpsertUserDefinedAgentAsync(agent, ct);
    }
}
