// Copyright (c) ShuaiHua Du. All rights reserved.

using Microsoft.Extensions.Primitives;
using static PeonyAI.Api.Extensions.PeonyAIServiceCollectionExtensions;

WebApplicationBuilder builder = WebApplication.CreateBuilder(args);
builder.Host.UseDefaultServiceProvider(options =>
{
    options.ValidateScopes = true;
    options.ValidateOnBuild = true;
});
builder.WebHost.ConfigureKestrel(options => options.AddServerHeader = false);
TelemetryExtensions.AddDevelopmentTelemetry(builder);

string configuredUrl = builder.Configuration["PEONYAI_HOST_URL"]
    ?? builder.Configuration["PeonyAI:HostUrl"]
    ?? "http://127.0.0.1:19900";
builder.WebHost.UseUrls(configuredUrl);

string dataDirectory = builder.Configuration["PEONYAI_DATA_DIR"]
    ?? builder.Configuration["PeonyAI:DataDirectory"]
    ?? Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.ApplicationData), "PeonyAI");
string databasePath = Path.Combine(dataDirectory, "peonyai.db");
string checkpointsRoot = Path.Combine(dataDirectory, "checkpoints");
string? hostToken = builder.Configuration["PEONYAI_HOST_TOKEN"];
WebApplication? runningApp = null;
string ResolveBoundUrl() => runningApp?.Urls.Single().TrimEnd('/')
    ?? throw new InvalidOperationException("The local host has not started.");
HostRuntimeEndpoint hostEndpoint = Uri.TryCreate(configuredUrl, UriKind.Absolute, out Uri? address) && address.Port == 0
    ? new HostRuntimeEndpoint(ResolveBoundUrl, hostToken)
    : new HostRuntimeEndpoint(configuredUrl.TrimEnd('/'), hostToken);
bool reportHostReady = builder.Configuration["PEONYAI_REPORT_HOST_READY"] == "1";
bool allowPackagedDesktop = builder.Configuration["PEONYAI_PACKAGED_DESKTOP"] == "1"
    && configuredUrl == "http://127.0.0.1:0"
    && !string.IsNullOrWhiteSpace(hostToken);

if (builder.Environment.IsDevelopment())
{
    builder.Services.AddPeonyAIApiDocuments();
}

builder.Services
    .AddPeonyAIWebApi(allowPackagedDesktop)
    .AddPeonyAIStorage(builder.Configuration, databasePath)
    .AddPeonyAICore(hostEndpoint, checkpointsRoot)
    .AddPeonyAIAgentAdapters();

WebApplication app = builder.Build();
runningApp = app;
await app.Services.GetRequiredService<AgentService>().InitializeAsync().ConfigureAwait(false);
await app.Services.GetRequiredService<AgentRuntimeInstaller>().LoadPreferredExecutablesAsync().ConfigureAwait(false);
app.Use(static (context, next) =>
{
    if (IsRestRequest(context))
    {
        string requestId = context.TraceIdentifier;
        string? traceId = Activity.Current?.TraceId.ToString();
        context.Response.OnStarting(() =>
        {
            context.Response.Headers["X-Request-Id"] = requestId;
            context.Response.Headers.AppendCommaSeparatedValues("Vary", RestApiVersionHeader);
            if (traceId is not null)
            {
                context.Response.Headers["X-Trace-Id"] = traceId;
            }

            return Task.CompletedTask;
        });
    }

    return next(context);
});
app.UseCors("local-electron");

if (!string.IsNullOrWhiteSpace(hostToken))
{
    app.UseMiddleware<HostTokenAuthenticationMiddleware>(hostToken);
}

app.UseWhen(IsRestRequest, branch =>
{
    branch.UseRequestLocalization();
    branch.UseExceptionHandler(static handler => handler.Run(static context =>
        ApiProblemDetailsFactory.WriteInternalErrorAsync(context)));
    branch.UseWhen(static context => context.Request.Headers.ContainsKey(RestApiVersionHeader), versioned =>
    {
        versioned.Use(static (context, next) =>
        {
            StringValues version = context.Request.Headers[RestApiVersionHeader];
            return version.Count == 1 && string.Equals(version[0], RestApiVersion, StringComparison.Ordinal)
                ? next(context)
                : ApiProblemDetailsFactory.WriteUnsupportedVersionAsync(context);
        });
        versioned.UseStatusCodePages(static status => ApiProblemDetailsFactory.WriteEmptyRestErrorAsync(status.HttpContext));
    });
});

app.MapControllers();
if (app.Environment.IsDevelopment())
{
    app.MapOpenApi();
}

using CancellationTokenRegistration readyRegistration = reportHostReady
    ? app.Lifetime.ApplicationStarted.Register(() => Console.WriteLine($"PEONYAI_HOST_READY {ResolveBoundUrl()}"))
    : default;
await app.RunAsync().ConfigureAwait(false);

static bool IsRestRequest(HttpContext context) => context.Request.Path.StartsWithSegments("/api")
    && context.GetEndpoint()?.Metadata.GetMetadata<SkipRestErrorHandlingAttribute>() is null;
