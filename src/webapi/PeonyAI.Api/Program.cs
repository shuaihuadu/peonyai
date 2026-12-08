// Copyright (c) ShuaiHua Du. All rights reserved.

WebApplicationBuilder builder = WebApplication.CreateBuilder(args);
PeonyAI.Api.Extensions.TelemetryExtensions.AddDevelopmentTelemetry(builder);

string configuredUrl = builder.Configuration["PEONYAI_HOST_URL"]
    ?? builder.Configuration["PeonyAI:HostUrl"]
    ?? "http://127.0.0.1:7845";
builder.WebHost.UseUrls(configuredUrl);

string dataDirectory = builder.Configuration["PEONYAI_DATA_DIR"]
    ?? builder.Configuration["PeonyAI:DataDirectory"]
    ?? Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.ApplicationData), "PeonyAI");
string databasePath = Path.Combine(dataDirectory, "peonyai.db");
string checkpointsRoot = Path.Combine(dataDirectory, "checkpoints");
string? hostToken = builder.Configuration["PEONYAI_HOST_TOKEN"];

PeonySqliteStore sqliteStore = new(databasePath);
await sqliteStore.InitializeAsync().ConfigureAwait(false);

builder.Services.AddHttpClient();
builder.Services.AddControllers(options =>
{
    options.SuppressImplicitRequiredAttributeForNonNullableReferenceTypes = true;
    options.Filters.Add(new EmptyBodyCompatibilityFilter());
}).AddJsonOptions(options =>
{
    options.JsonSerializerOptions.Converters.Add(new JsonStringEnumConverter());
});
builder.Services.ConfigureHttpJsonOptions(options =>
{
    options.SerializerOptions.Converters.Add(new JsonStringEnumConverter());
});
builder.Services.Configure<ApiBehaviorOptions>(options =>
{
    options.SuppressMapClientErrors = true;
    options.InvalidModelStateResponseFactory = _ => new BadRequestResult();
});
builder.Services.AddSingleton<HostHealthService>();
builder.Services.AddSingleton<AgentService>();
builder.Services.AddSingleton<ModelProviderService>();
builder.Services.AddSingleton<WorkspaceService>();
builder.Services.AddSingleton<TaskService>();
builder.Services.AddSingleton<SkillService>();
builder.Services.AddSingleton<McpService>();
builder.Services.AddSingleton<ScheduleService>();
builder.Services.AddSingleton(sqliteStore);
builder.Services.AddSingleton<IWorkspaceStore>(sqliteStore);
builder.Services.AddSingleton(new HostRuntimeEndpoint(configuredUrl.TrimEnd('/'), hostToken));
builder.Services.AddSingleton<IModelSecretStore, InMemoryModelSecretStore>();
builder.Services.AddSingleton<ChatClientFactory>();
builder.Services.AddSingleton<ExternalAgentEnvironmentResolver>();
builder.Services.AddSingleton<AnthropicMessagesBridge>();
builder.Services.AddSingleton(new FileGuardService(sqliteStore, checkpointsRoot));
builder.Services.AddSingleton<IApprovalBroker, InMemoryApprovalBroker>();
builder.Services.AddSingleton<BuiltInToolRegistry>();
builder.Services.AddSingleton<SkillDirectoryScanner>();
builder.Services.AddSingleton<RuntimeEnvironmentService>();
builder.Services.AddSingleton<McpClientManager>();
builder.Services.AddSingleton<IAgentAdapter, PeonyBuiltInAgentAdapter>();
builder.Services.AddPeonyAICodex();
builder.Services.AddPeonyAIClaudeCode();
builder.Services.AddPeonyAIGithubCopilot();
builder.Services.AddPeonyAIPiAgent();
builder.Services.AddPeonyAIAntigravity();
builder.Services.AddSingleton<AgentRegistry>();
builder.Services.AddSingleton<AgentRuntimeInstaller>();
builder.Services.AddSingleton<TaskExecutionCoordinator>();
builder.Services.AddSingleton<ScheduleExecutor>();
builder.Services.AddHostedService<ScheduleRunnerService>();

builder.Services.AddCors(options =>
{
    options.AddPolicy("local-electron", policy => policy
        .WithOrigins("http://localhost:6888", "http://127.0.0.1:6888", "http://127.0.0.1:6800")
        .AllowAnyHeader()
        .AllowAnyMethod());
});

WebApplication app = builder.Build();
await app.Services.GetRequiredService<AgentRuntimeInstaller>().LoadPreferredExecutablesAsync().ConfigureAwait(false);
app.UseCors("local-electron");

if (!string.IsNullOrWhiteSpace(hostToken))
{
    app.Use(async (context, next) =>
    {
        if (context.Request.Path.Equals("/health", StringComparison.OrdinalIgnoreCase))
        {
            await next().ConfigureAwait(false);
            return;
        }

        string? provided = context.Request.Headers["X-PeonyAI-Token"].FirstOrDefault();
        if (string.IsNullOrEmpty(provided)
            && context.Request.Path.StartsWithSegments("/compat/anthropic", StringComparison.OrdinalIgnoreCase))
        {
            provided = context.Request.Headers["x-api-key"].FirstOrDefault();
            if (string.IsNullOrEmpty(provided))
            {
                string? authHeader = context.Request.Headers.Authorization.FirstOrDefault();
                if (!string.IsNullOrWhiteSpace(authHeader)
                    && authHeader.StartsWith("Bearer ", StringComparison.OrdinalIgnoreCase))
                {
                    provided = authHeader["Bearer ".Length..].Trim();
                }
            }
        }

        if (!string.Equals(provided, hostToken, StringComparison.Ordinal))
        {
            context.Response.StatusCode = StatusCodes.Status401Unauthorized;
            await context.Response.WriteAsJsonAsync(new { error = "Unauthorized host request." }).ConfigureAwait(false);
            return;
        }

        await next().ConfigureAwait(false);
    });
}

app.MapControllers();

await app.RunAsync().ConfigureAwait(false);
