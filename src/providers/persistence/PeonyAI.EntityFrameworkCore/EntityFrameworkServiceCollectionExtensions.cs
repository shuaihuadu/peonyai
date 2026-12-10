// Copyright (c) ShuaiHua Du. All rights reserved.

namespace PeonyAI.EntityFrameworkCore;

/// <summary>注册公共 EF 领域仓储接口。</summary>
internal static class EntityFrameworkServiceCollectionExtensions
{
    /// <summary>使用 Provider 注册的上下文工厂装配迁移器和领域仓储。</summary>
    /// <typeparam name="TContext">所选 Provider 的上下文类型。</typeparam>
    /// <param name="services">服务集合。</param>
    /// <returns>服务集合。</returns>
    internal static IServiceCollection AddEntityFrameworkRepositories<TContext>(this IServiceCollection services)
        where TContext : PeonyAIDbContext
    {
        services.TryAddSingleton<IPeonyAIDbContextFactory, PeonyAIDbContextFactory<TContext>>();
        services.TryAddTransient<IPersistenceProvider, EntityFrameworkPersistenceProvider>();
        services.TryAddSingleton<DatabaseMigrator>();
        services.TryAddSingleton<IDatabaseMigrator>(provider => provider.GetRequiredService<DatabaseMigrator>());
        services.TryAddSingleton<IProfileRepository, ProfileRepository>();
        services.TryAddSingleton<IModelProviderRepository, ModelProviderRepository>();
        services.TryAddSingleton<IUserDefinedAgentRepository, UserDefinedAgentRepository>();
        services.TryAddSingleton<IFolderRepository, FolderRepository>();
        services.TryAddSingleton<ITaskRepository, TaskRepository>();
        services.TryAddSingleton<ITaskEventStore, TaskEventStore>();
        services.TryAddSingleton<IFileChangeRepository, FileChangeRepository>();
        services.TryAddSingleton<ISkillPathRepository, SkillPathRepository>();
        services.TryAddSingleton<IMcpServerRepository, McpServerRepository>();
        services.TryAddSingleton<IScheduleRepository, ScheduleRepository>();
        services.TryAddSingleton<IAppSettingsStore, AppSettingsStore>();
        return services;
    }
}
