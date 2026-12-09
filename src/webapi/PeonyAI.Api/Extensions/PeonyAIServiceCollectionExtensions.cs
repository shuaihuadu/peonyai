// Copyright (c) ShuaiHua Du. All rights reserved.

namespace PeonyAI.Api.Extensions;

/// <summary>
/// 按领域模块组织 Peony AI 本地宿主的依赖注入装配扩展，避免 <c>Program.cs</c> 膨胀为单体装配脚本。
/// </summary>
public static class PeonyAIServiceCollectionExtensions
{
    /// <summary>
    /// 注册本地 SQLite 存储及其所有领域仓储窄接口。
    /// </summary>
    /// <param name="services">服务集合。</param>
    /// <param name="store">已初始化的本地存储实例。</param>
    /// <returns>服务集合。</returns>
    public static IServiceCollection AddPeonyAIStorage(this IServiceCollection services, PeonySqliteStore store)
    {
        ArgumentNullException.ThrowIfNull(services);
        ArgumentNullException.ThrowIfNull(store);

        services.AddSingleton<IWorkspaceStore>(store);
        services.AddSingleton<IProfileRepository>(store);
        services.AddSingleton<IModelProviderRepository>(store);
        services.AddSingleton<ICustomAgentRepository>(store);
        services.AddSingleton<IFolderRepository>(store);
        services.AddSingleton<ITaskRepository>(store);
        services.AddSingleton<ITaskEventStore>(store);
        services.AddSingleton<IFileChangeRepository>(store);
        services.AddSingleton<ISkillPathRepository>(store);
        services.AddSingleton<IMcpServerRepository>(store);
        services.AddSingleton<IScheduleRepository>(store);
        services.AddSingleton<IAppSettingsStore>(store);
        return services;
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

        services.AddSingleton<HostHealthService>();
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
        services.AddSingleton<IAgentAdapter, PeonyBuiltInAgentAdapter>();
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
