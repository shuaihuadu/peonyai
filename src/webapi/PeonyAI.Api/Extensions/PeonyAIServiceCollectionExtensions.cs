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

        services.AddPeonyAI(configuration).UsePersistence(databasePath);

        string provider = configuration["PEONYAI_DATABASE_PROVIDER"] ?? configuration["PeonyAI:Database:Provider"] ?? "Sqlite";
        string databaseLocation = provider.ToLowerInvariant() switch
        {
            "sqlite" => Path.GetFullPath(databasePath),
            "sqlserver" => "SqlServer",
            _ => "PostgreSql",
        };
        services.AddSingleton(new HostHealthService(databaseLocation));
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
        services.AddHttpClient("model-api").ConfigurePrimaryHttpMessageHandler(() => new HttpClientHandler { AllowAutoRedirect = false, UseCookies = false });
        services.AddSingleton<IModelAuthenticationStrategy, NoneModelAuthenticationStrategy>();
        services.AddSingleton<IModelAuthenticationStrategy, ApiKeyModelAuthenticationStrategy>();
        services.AddSingleton<IModelAuthenticationStrategy, AzureCliModelAuthenticationStrategy>();
        services.AddSingleton<IModelAuthenticationStrategy, ClientSecretModelAuthenticationStrategy>();
        services.AddSingleton<ModelConnectionResolver>();
        services.AddSingleton<IChatClientProvider, OpenAIChatClientProvider>();
        services.AddSingleton<IChatClientProvider, OpenAIResponsesChatClientProvider>();
        services.AddSingleton<IChatClientProvider, ClaudeMessagesChatClientProvider>();
        services.AddSingleton<IChatClientProvider, GeminiGenerateContentChatClientProvider>();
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

        services.Configure<RequestLocalizationOptions>(options =>
        {
            CultureInfo[] supportedCultures = [CultureInfo.GetCultureInfo("zh-CN"), CultureInfo.GetCultureInfo("en-US")];
            options.DefaultRequestCulture = new RequestCulture(CultureInfo.InvariantCulture, supportedCultures[0]);
            options.SupportedCultures = [CultureInfo.InvariantCulture];
            options.SupportedUICultures = supportedCultures;
            options.RequestCultureProviders = [new CustomRequestCultureProvider(ResolveErrorCultureAsync)];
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

    private static Task<ProviderCultureResult?> ResolveErrorCultureAsync(HttpContext context)
    {
        foreach (var language in context.Request.GetTypedHeaders().AcceptLanguage.OrderByDescending(static language => language.Quality ?? 1))
        {
            if (language.Quality == 0)
            {
                continue;
            }

            string tag = language.Value.ToString();
            string primaryTag = tag.Split('-', 2)[0];
            string? culture = primaryTag.ToLowerInvariant() switch
            {
                "zh" => "zh-CN",
                "en" => "en-US",
                _ => null,
            };
            if (culture is not null)
            {
                return Task.FromResult<ProviderCultureResult?>(new(string.Empty, culture));
            }
        }

        return Task.FromResult<ProviderCultureResult?>(null);
    }
}
