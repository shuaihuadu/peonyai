// Copyright (c) ShuaiHua Du. All rights reserved.

namespace PeonyAI.Api.Extensions;

/// <summary>
/// 按领域模块组织 Peony AI 本地宿主的依赖注入装配扩展，避免 <c>Program.cs</c> 膨胀为单体装配脚本。
/// </summary>
public static class PeonyAIServiceCollectionExtensions
{
    /// <summary>
    /// 按配置选择 SQLite、SQL Server 或 PostgreSQL 并注册公共 EF 仓储。
    /// </summary>
    /// <param name="services">服务集合。</param>
    /// <param name="configuration">宿主配置。</param>
    /// <param name="databasePath">默认 SQLite 文件路径。</param>
    /// <returns>服务集合。</returns>
    public static IServiceCollection AddPeonyAIStorage(this IServiceCollection services, IConfiguration configuration, string databasePath)
    {
        ArgumentNullException.ThrowIfNull(services);
        ArgumentNullException.ThrowIfNull(configuration);
        string provider = configuration["PEONYAI_DATABASE_PROVIDER"] ?? configuration["PeonyAI:Database:Provider"] ?? "Sqlite";
        string? connectionString = configuration["PEONYAI_DATABASE_CONNECTION_STRING"] ?? configuration["PeonyAI:Database:ConnectionString"];
        string normalizedProvider = provider.ToLowerInvariant();
        IServiceCollection registeredServices = normalizedProvider switch
        {
            "sqlite" => services.AddPeonyAISqliteStorage(databasePath),
            "sqlserver" => services.AddPeonyAISqlServerStorage(connectionString ?? throw new InvalidOperationException("SQL Server requires a database connection string.")),
            "postgresql" => services.AddPeonyAIPostgreSqlStorage(connectionString ?? throw new InvalidOperationException("PostgreSQL requires a database connection string.")),
            _ => throw new InvalidOperationException("Unsupported workspace database provider."),
        };
        string databaseLocation = normalizedProvider switch
        {
            "sqlite" => Path.GetFullPath(databasePath),
            "sqlserver" => "SqlServer",
            _ => "PostgreSql",
        };
        registeredServices.AddSingleton(new HostHealthService(databaseLocation));
        return registeredServices;
    }

    /// <summary>
    /// 注册 Peony AI 核心引擎、模型工厂、执行协调器、文件保护、扩展管理与应用服务。
    /// </summary>
    /// <param name="services">服务集合。</param>
    /// <param name="hostEndpoint">本地宿主监听地址与认证令牌。</param>
    /// <param name="checkpointsRoot">文件修改快照根目录。</param>
    /// <returns>服务集合。</returns>
    public static IServiceCollection AddPeonyAICore(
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
        services.AddSingleton<ChatClientFactory>();
        services.AddSingleton<ExternalAgentEnvironmentResolver>();
        services.AddSingleton<AnthropicMessagesBridge>();
        services.AddSingleton<FileGuardService>(sp => new FileGuardService(sp.GetRequiredService<IFileChangeRepository>(), checkpointsRoot));
        services.AddSingleton<IWorkspaceFileGuard>(sp => sp.GetRequiredService<FileGuardService>());
        services.AddSingleton<IApprovalBroker, InMemoryApprovalBroker>();
        services.AddSingleton<IApprovalPolicy, DefaultApprovalPolicy>();
        services.AddSingleton<BuiltInToolRegistry>();
        services.AddSingleton<SkillDirectoryScanner>();
        services.AddSingleton<RuntimeEnvironmentService>();
        services.AddSingleton<McpClientManager>();
        services.AddSingleton<AgentRegistry>();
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

    /// <summary>
    /// 注册内置 Peony Agent 及全部外部运行时适配器。
    /// </summary>
    /// <param name="services">服务集合。</param>
    /// <returns>服务集合。</returns>
    public static IServiceCollection AddPeonyAIAgentAdapters(this IServiceCollection services)
    {
        ArgumentNullException.ThrowIfNull(services);
        services.AddSingleton<IAgentAdapter, PeonyAgentAdapter>();
        services.AddPeonyAICodex();
        services.AddPeonyAIClaudeCode();
        services.AddPeonyAIGithubCopilot();
        services.AddPeonyAIPiAgent();
        services.AddPeonyAIAntigravity();
        return services;
    }

    /// <summary>
    /// 注册 ASP.NET Core 控制器、JSON 枚举转换、空请求体兼容与本地 Electron CORS 策略。
    /// </summary>
    /// <param name="services">服务集合。</param>
    /// <returns>服务集合。</returns>
    public static IServiceCollection AddPeonyAIWebApi(this IServiceCollection services)
    {
        ArgumentNullException.ThrowIfNull(services);

        services.AddHttpClient();
        services.AddControllers(options =>
        {
            options.SuppressImplicitRequiredAttributeForNonNullableReferenceTypes = true;
            options.Filters.Add(new EmptyBodyCompatibilityFilter());
        }).AddJsonOptions(options =>
        {
            options.JsonSerializerOptions.Converters.Add(new JsonStringEnumConverter());
        });

        services.ConfigureHttpJsonOptions(options =>
        {
            options.SerializerOptions.Converters.Add(new JsonStringEnumConverter());
        });

        services.Configure<ApiBehaviorOptions>(options =>
        {
            options.SuppressMapClientErrors = true;
            options.InvalidModelStateResponseFactory = _ => new BadRequestResult();
        });

        services.AddCors(options =>
        {
            options.AddPolicy("local-electron", policy => policy
                .WithOrigins("http://localhost:6888", "http://127.0.0.1:6888", "http://127.0.0.1:6800")
                .AllowAnyHeader()
                .AllowAnyMethod());
        });

        return services;
    }
}
