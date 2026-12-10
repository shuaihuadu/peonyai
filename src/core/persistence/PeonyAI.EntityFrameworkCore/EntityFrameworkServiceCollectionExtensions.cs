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
        services.AddSingleton<Func<PeonyAIDbContext>>(provider =>
            () => provider.GetRequiredService<IDbContextFactory<TContext>>().CreateDbContext());
        services.AddSingleton<DatabaseMigrator>(provider => new(provider.GetRequiredService<Func<PeonyAIDbContext>>()));
        services.AddSingleton<IProfileRepository>(provider => new ProfileRepository(provider.GetRequiredService<Func<PeonyAIDbContext>>()));
        services.AddSingleton<IModelProviderRepository>(provider => new ModelProviderRepository(provider.GetRequiredService<Func<PeonyAIDbContext>>()));
        services.AddSingleton<IUserDefinedAgentRepository>(provider => new UserDefinedAgentRepository(provider.GetRequiredService<Func<PeonyAIDbContext>>()));
        services.AddSingleton<IFolderRepository>(provider => new FolderRepository(provider.GetRequiredService<Func<PeonyAIDbContext>>()));
        services.AddSingleton<ITaskRepository>(provider => new TaskRepository(provider.GetRequiredService<Func<PeonyAIDbContext>>()));
        services.AddSingleton<ITaskEventStore>(provider => new TaskEventStore(provider.GetRequiredService<Func<PeonyAIDbContext>>()));
        services.AddSingleton<IFileChangeRepository>(provider => new FileChangeRepository(provider.GetRequiredService<Func<PeonyAIDbContext>>()));
        services.AddSingleton<ISkillPathRepository>(provider => new SkillPathRepository(provider.GetRequiredService<Func<PeonyAIDbContext>>()));
        services.AddSingleton<IMcpServerRepository>(provider => new McpServerRepository(provider.GetRequiredService<Func<PeonyAIDbContext>>()));
        services.AddSingleton<IScheduleRepository>(provider => new ScheduleRepository(provider.GetRequiredService<Func<PeonyAIDbContext>>()));
        services.AddSingleton<IAppSettingsStore>(provider => new AppSettingsStore(provider.GetRequiredService<Func<PeonyAIDbContext>>()));
        return services;
    }
}
