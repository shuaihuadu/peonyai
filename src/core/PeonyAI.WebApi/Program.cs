// Copyright (c) ShuaiHua Du. All rights reserved.

using System.Security.Claims;
using System.Threading.RateLimiting;
using PeonyAI;
using PeonyAI.Cache.InMemory;
using PeonyAI.FileStorage.Local;
using PeonyAI.Persistence.EFCore.Postgres.DependencyInjection;
using PeonyAI.Queue.Redis;
using PeonyAI.VectorStore.InMemory;
using PeonyAI.WebApi;
using PeonyAI.WebApi.Errors;
using PeonyAI.WebApi.Protocols;
using Microsoft.AspNetCore.RateLimiting;
using OpenTelemetry.Logs;
using OpenTelemetry.Metrics;
using OpenTelemetry.Resources;
using OpenTelemetry.Trace;
using Scalar.AspNetCore;

WebApplicationBuilder builder = WebApplication.CreateBuilder(args);
Uri? aspireOtlpEndpoint = builder.Configuration.GetValue<Uri>("PeonyAI:OpenTelemetry:AspireOtlpEndpoint");

builder.Services.AddOpenTelemetry()
    .ConfigureResource(resource => resource.AddService("peonyai-webapi"))
    .WithTracing(tracing =>
    {
        _ = tracing
            .AddSource("PeonyAI.Agent")
            .AddAspNetCoreInstrumentation()
            .AddHttpClientInstrumentation()
            .AddOtlpExporter();
        if (aspireOtlpEndpoint is not null)
        {
            _ = tracing.AddOtlpExporter("aspire", options => options.Endpoint = aspireOtlpEndpoint);
        }
    })
    .WithMetrics(metrics =>
    {
        _ = metrics
            .AddMeter("PeonyAI.Agent")
            .AddAspNetCoreInstrumentation()
            .AddHttpClientInstrumentation()
            .AddRuntimeInstrumentation()
            .AddOtlpExporter();
        if (aspireOtlpEndpoint is not null)
        {
            _ = metrics.AddOtlpExporter("aspire", options => options.Endpoint = aspireOtlpEndpoint);
        }
    });
builder.Logging.AddOpenTelemetry(logging =>
{
    _ = logging
        .SetResourceBuilder(ResourceBuilder.CreateDefault().AddService("peonyai-webapi"))
        .AddOtlpExporter();
    if (aspireOtlpEndpoint is not null)
    {
        _ = logging.AddOtlpExporter("aspire", options => options.Endpoint = aspireOtlpEndpoint);
    }
});

// ADR-019：PeonyAI.WebApi 仅注册 IQueueProvider enqueue 侧，不跑 consumer（consumer 归 PeonyAI.Worker）。
// dev 默认 Provider 组合：Postgres（ADR-005 docker-compose 默认）+ 进程内 Cache/Queue/FileStorage/VectorStore。
// prod 切换到 MinIO/AzureBlob/Redis/Qdrant 的 Use*() 扩展待对应 provider csproj 落地实现后接入。
IPeonyAIBuilder peonyaiBuilder = builder.Services.AddPeonyAI(builder.Configuration)
    .UsePostgres(builder.Configuration.GetConnectionString("PeonyAI") ?? throw new InvalidOperationException("Missing ConnectionStrings:PeonyAI."))
    .UseInMemoryCache()
    .UseRedisQueue(builder.Configuration.GetConnectionString("redis") ?? throw new InvalidOperationException("Missing ConnectionStrings:redis."))
    .UseLocalFileSystemFileStorage()
    .UseInMemoryVectorStore()
    .UseDefaultAuthService()
    .UseDefaultAgentServices()
    .UseDefaultConversationService()
    .UseDefaultToolService()
    .UseDefaultSkillService()
    .UseDefaultKnowledgeBaseService()
    .UseDefaultAgentRuntime()
    .UseLiteLLM();

peonyaiBuilder.Build();

builder.Services.AddSessionAuthentication();
builder.Services.AddAgentProtocols();
builder.Services.AddControllers();
builder.Services.AddExceptionHandler<ApiExceptionHandler>();
builder.Services.AddProblemDetails();
builder.Services.AddOpenApi();

// 登录 / 解锁按客户端 IP 限流，防止密码暴力枚举（AuthController 上的 [EnableRateLimiting] 引用此策略名）。
builder.Services.AddRateLimiter(options =>
{
    options.RejectionStatusCode = StatusCodes.Status429TooManyRequests;
    options.AddFixedWindowLimiter(AuthorizationPolicies.AuthRateLimiterPolicy, limiterOptions =>
    {
        limiterOptions.PermitLimit = 10;
        limiterOptions.Window = TimeSpan.FromMinutes(1);
        limiterOptions.QueueLimit = 0;
    });
    options.AddPolicy(AuthorizationPolicies.ModelTestRateLimiterPolicy, httpContext =>
        RateLimitPartition.GetFixedWindowLimiter(
            httpContext.User.FindFirst(ClaimTypes.NameIdentifier)?.Value
                ?? httpContext.Connection.RemoteIpAddress?.ToString()
                ?? "anonymous",
            _ => new FixedWindowRateLimiterOptions
            {
                PermitLimit = 5,
                Window = TimeSpan.FromMinutes(1),
                QueueLimit = 0,
            }));
});

WebApplication app = builder.Build();

if (app.Environment.IsDevelopment())
{
    app.MapOpenApi();
    app.MapScalarApiReference();
}

app.UseExceptionHandler();
app.UseAuthentication();
app.UseAuthorization();
app.UseRateLimiter();

app.MapGet("/", (IHostEnvironment environment) => environment.IsDevelopment()
    ? Results.Redirect("/scalar/v1")
    : Results.Ok(new { name = "PeonyAI WebApi", status = "running" }));
app.MapGet("/healthz", () => Results.Ok(new { status = "healthy" }));
app.MapControllers();
app.MapAgentProtocols(AuthorizationPolicies.RequireAuthenticatedUser);

app.Run();
