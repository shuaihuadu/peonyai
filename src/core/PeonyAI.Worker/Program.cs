// Copyright (c) ShuaiHua Du. All rights reserved.

using PeonyAI;
using PeonyAI.Cache.InMemory;
using PeonyAI.ContentDecoder;
using PeonyAI.ContentDecoder.AzureDocumentIntelligence;
using PeonyAI.FileStorage.Local;
using PeonyAI.Ocr.AzureDocumentIntelligence;
using PeonyAI.Persistence.EFCore.Postgres.DependencyInjection;
using PeonyAI.Queue.Redis;
using PeonyAI.VectorStore.InMemory;
using PeonyAI.Worker.KnowledgeBase;
using OpenTelemetry.Logs;
using OpenTelemetry.Metrics;
using OpenTelemetry.Resources;
using OpenTelemetry.Trace;

HostApplicationBuilder builder = Host.CreateApplicationBuilder(args);
Uri? aspireOtlpEndpoint = builder.Configuration.GetValue<Uri>("PeonyAI:OpenTelemetry:AspireOtlpEndpoint");

builder.Services.AddOpenTelemetry()
    .ConfigureResource(resource => resource.AddService("peonyai-worker"))
    .WithTracing(tracing =>
    {
        _ = tracing
            .AddSource("PeonyAI.Agent")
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
        .SetResourceBuilder(ResourceBuilder.CreateDefault().AddService("peonyai-worker"))
        .AddOtlpExporter();
    if (aspireOtlpEndpoint is not null)
    {
        _ = logging.AddOtlpExporter("aspire", options => options.Endpoint = aspireOtlpEndpoint);
    }
});

// ADR-019：PeonyAI.Worker 是后台进程（RedisStream consumer 侧 + DurableTask runner），不开 HTTP 业务端口。
// dev 默认 Provider 组合与 PeonyAI.WebApi 对称；prod 切换到 MinIO/AzureBlob/Redis/Qdrant 待对应 provider csproj 落地后接入。
IPeonyAIBuilder peonyaiBuilder = builder.Services.AddPeonyAI(builder.Configuration)
    .UsePostgres(builder.Configuration.GetConnectionString("PeonyAI") ?? throw new InvalidOperationException("Missing ConnectionStrings:PeonyAI."))
    .UseInMemoryCache()
    .UseRedisQueue(builder.Configuration.GetConnectionString("redis") ?? throw new InvalidOperationException("Missing ConnectionStrings:redis."))
    .UseLocalFileSystemFileStorage()
    .UseInMemoryVectorStore()
    .UseKnowledgeBaseContentDecoders()
    .UseDefaultAuthService()
    .UseDefaultAgentServices()
    .UseDefaultToolService()
    //.UseDefaultSessionService()
    .UseDefaultSkillService()
    .UseDefaultAgentRuntime()
    .UseLiteLLM();

string? contentDecoderProvider = builder.Configuration["PeonyAI:Providers:ContentDecoder"];
if (string.Equals(contentDecoderProvider, "AzureDocumentIntelligence", StringComparison.OrdinalIgnoreCase))
{
    _ = peonyaiBuilder.UseAzureDocumentIntelligenceContentDecoder();
}
else if (!string.IsNullOrWhiteSpace(contentDecoderProvider))
{
    throw new InvalidOperationException($"Unsupported content decoder Provider '{contentDecoderProvider}'.");
}

string? ocrProvider = builder.Configuration["PeonyAI:Providers:Ocr"];
if (string.Equals(ocrProvider, "AzureDocumentIntelligence", StringComparison.OrdinalIgnoreCase))
{
    _ = peonyaiBuilder.UseAzureDocumentIntelligenceOcr();
}
else if (!string.IsNullOrWhiteSpace(ocrProvider))
{
    throw new InvalidOperationException($"Unsupported OCR Provider '{ocrProvider}'.");
}

peonyaiBuilder.Build();

builder.Services.AddOptions<KnowledgeBaseContentDecoderOptions>()
    .Bind(builder.Configuration.GetSection("PeonyAI:ContentDecoder"));
builder.Services.AddSingleton<KnowledgeBaseDocumentParser>();
builder.Services.AddScoped<KnowledgeBaseDocumentParseHandler>();
builder.Services.AddHostedService<KnowledgeBaseDocumentParseWorker>();

IHost host = builder.Build();

// Worker 不跑 Migration 或 Seed；两者只由 PeonyAI.Migrator 一次性进程执行（ADR-024）。

host.Run();
