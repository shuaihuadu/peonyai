// Copyright (c) ShuaiHua Du. All rights reserved.

using PeonyAI.Persistence.EFCore.Interceptors;
using PeonyAI.Persistence.EFCore.Repositories;
using Microsoft.EntityFrameworkCore.Diagnostics;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.DependencyInjection.Extensions;

namespace PeonyAI.Persistence.EFCore.DependencyInjection;

/// <summary>
/// 注册 EF Core 持久化家族的共享基础服务，不绑定具体数据库提供程序。
/// 最终适配器分别通过对应扩展方法注册数据库上下文选项和初始化器。
/// </summary>
internal static class PeonyAIPersistenceEfCoreServiceCollectionExtensions
{
    internal static IServiceCollection AddEfCorePersistenceBase(this IServiceCollection services)
    {
        services.AddOptions<PersistenceOptions>().BindConfiguration("PeonyAI:Persistence");

        services.TryAddSingleton(TimeProvider.System);
        services.AddScoped<IPersistenceProvider, EfCorePersistenceProvider>();
        services.AddSingleton<ISaveChangesInterceptor, AuditingSaveChangesInterceptor>();
        services.AddScoped<PeonyAISeeder>();
        services.AddScoped<MigrationRunner>();

        services.AddScoped<IAgentRepository, AgentRepository>();
        services.AddScoped<IAgentVersionRepository, AgentVersionRepository>();
        services.AddScoped<IUserRepository, UserRepository>();
        services.AddScoped<IAgentToolRepository, AgentToolRepository>();
        services.AddScoped<IAgentConversationRepository, AgentConversationRepository>();
        services.AddScoped<IAgentChatMessageRepository, AgentChatMessageRepository>();
        services.AddScoped<IAgentSessionStateRepository, AgentSessionStateRepository>();
        services.AddScoped<IAgentSkillRepository, AgentSkillRepository>();
        services.AddScoped<IKnowledgeBaseRepository, KnowledgeBaseRepository>();
        services.AddScoped<IKnowledgeBaseDocumentRepository, KnowledgeBaseDocumentRepository>();

        return services;
    }
}
