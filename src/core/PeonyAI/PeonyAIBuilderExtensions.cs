// Copyright (c) ShuaiHua Du. All rights reserved.

using Microsoft.Extensions.DependencyInjection;
using PeonyAI.Persistence.EntityFrameworkCore.PostgreSql;
using PeonyAI.Persistence.EntityFrameworkCore.Sqlite;
using PeonyAI.Persistence.EntityFrameworkCore.SqlServer;

namespace PeonyAI;

/// <summary>提供 Peony AI 模块的构建器扩展方法，由核心组装工程统一选择并装配具体基础设施提供程序。</summary>
public static class PeonyAIBuilderExtensions
{
    /// <summary>注册核心引擎、模型、工作空间和调度服务。</summary>
    /// <param name="services">服务集合。</param>
    /// <param name="hostEndpoint">宿主提供的本地运行时地址与令牌。</param>
    /// <param name="checkpointsRoot">文件修改快照根目录。</param>
    /// <returns>服务集合。</returns>
    public static IServiceCollection AddPeonyAICoreServices(
        this IServiceCollection services,
        HostRuntimeEndpoint hostEndpoint,
        string checkpointsRoot)
    {
        ArgumentNullException.ThrowIfNull(services);
        ArgumentNullException.ThrowIfNull(hostEndpoint);

        services.AddSingleton(hostEndpoint);
        services.AddSingleton(TimeProvider.System);
        services.AddSingleton<IExecutableLocator>(DefaultExecutableLocator.Shared);
        services.AddSingleton<IExternalProcessRunner>(ExternalProcessRunner.Shared);
        services.AddSingleton<IStdioJsonRpcClientFactory>(StdioJsonRpcClientFactory.Shared);
        services.AddSingleton<IModelSecretStore, InMemoryModelSecretStore>();
        services.AddHttpClient("model-api").ConfigurePrimaryHttpMessageHandler(() => new HttpClientHandler { AllowAutoRedirect = false, UseCookies = false });
        services.AddSingleton<IModelAuthenticationStrategy, NoneModelAuthenticationStrategy>();
        services.AddSingleton<IModelAuthenticationStrategy, ApiKeyModelAuthenticationStrategy>();
        services.AddSingleton<IModelAuthenticationStrategy, AzureCliModelAuthenticationStrategy>();
        services.AddSingleton<IModelAuthenticationStrategy, ClientSecretModelAuthenticationStrategy>();
        services.AddSingleton(_ => TokenModelAuthentication.CreateDefaultAzureStrategy(static () => new DefaultAzureCredential()));
        services.AddSingleton<ModelConnectionResolver>();
        services.AddSingleton<IChatClientProvider, OpenAIChatClientProvider>();
        services.AddSingleton<IChatClientProvider, OpenAIResponsesChatClientProvider>();
        services.AddSingleton<IChatClientProvider, ClaudeMessagesChatClientProvider>();
        services.AddSingleton<IChatClientProvider, GeminiGenerateContentChatClientProvider>();
        services.AddSingleton<ChatClientFactory>();
        services.AddSingleton<ExternalAgentEnvironmentResolver>();
        services.AddSingleton<FileGuardService>(sp => new FileGuardService(sp.GetRequiredService<IFileChangeRepository>(), checkpointsRoot, sp.GetRequiredService<ITaskEventStore>()));
        services.AddSingleton<IWorkspaceFileGuard>(sp => sp.GetRequiredService<FileGuardService>());
        services.AddSingleton<IApprovalBroker, InMemoryApprovalBroker>();
        services.AddSingleton<IApprovalPolicy, DefaultApprovalPolicy>();
        services.AddSingleton<BuiltInToolRegistry>();
        services.AddSingleton<SkillDirectoryScanner>();
        services.AddSingleton<RuntimeEnvironmentService>();
        services.AddSingleton<McpClientManager>();
        services.AddSingleton<PeonyMcpTools>();
        services.AddSingleton<AgentRegistry>();
        services.AddSingleton<PeonyAgentFactory>();
        services.AddSingleton<AgentResolver>();
        services.AddSingleton<AgentRuntimeInstaller>();
        services.AddSingleton<TaskExecutionCoordinator>();
        services.AddSingleton<ScheduleExecutor>();
        services.AddHostedService<ScheduleRunnerService>();

        services.AddSingleton<AgentService>();
        services.AddSingleton<ModelProviderService>();
        services.AddSingleton<WorkspaceService>();
        services.AddSingleton<TaskService>();
        services.AddSingleton<SkillService>();
        services.AddSingleton<McpService>();
        services.AddSingleton<ScheduleService>();
        return services;
    }

    /// <summary>按宿主配置选择 SQLite、SQL Server 或 PostgreSQL 并注册持久化仓储与迁移器。</summary>
    /// <param name="builder">Peony AI 服务构建器。</param>
    /// <param name="defaultSqlitePath">使用 SQLite 提供程序时的默认数据库文件路径。</param>
    /// <returns>传入的构建器，便于链式配置。</returns>
    public static PeonyAIBuilder UsePersistence(this PeonyAIBuilder builder, string? defaultSqlitePath = null)
    {
        ArgumentNullException.ThrowIfNull(builder);

        string provider = builder.Configuration["PEONYAI_DATABASE_PROVIDER"]
            ?? builder.Configuration["PeonyAI:Database:Provider"]
            ?? "Sqlite";
        string? connectionString = builder.Configuration["PEONYAI_DATABASE_CONNECTION_STRING"]
            ?? builder.Configuration["PeonyAI:Database:ConnectionString"];
        string normalizedProvider = provider.ToLowerInvariant();

        _ = normalizedProvider switch
        {
            "sqlite" => builder.Services.AddPeonyAISqliteStorage(
                defaultSqlitePath ?? throw new InvalidOperationException("SQLite requires a database file path.")),
            "sqlserver" => builder.Services.AddPeonyAISqlServerStorage(
                connectionString ?? throw new InvalidOperationException("SQL Server requires a database connection string.")),
            "postgresql" => builder.Services.AddPeonyAIPostgreSqlStorage(
                connectionString ?? throw new InvalidOperationException("PostgreSQL requires a database connection string.")),
            _ => throw new InvalidOperationException("Unsupported workspace database provider."),
        };

        return builder;
    }
}
