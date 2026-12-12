// Copyright (c) ShuaiHua Du. All rights reserved.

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
    ?? "http://127.0.0.1:7845";
builder.WebHost.UseUrls(configuredUrl);

string dataDirectory = builder.Configuration["PEONYAI_DATA_DIR"]
    ?? builder.Configuration["PeonyAI:DataDirectory"]
    ?? Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.ApplicationData), "PeonyAI");
string databasePath = Path.Combine(dataDirectory, "peonyai.db");
string checkpointsRoot = Path.Combine(dataDirectory, "checkpoints");
string? hostToken = builder.Configuration["PEONYAI_HOST_TOKEN"];

builder.Services
    .AddPeonyAIWebApi()
    .AddPeonyAIStorage(builder.Configuration, databasePath)
    .AddPeonyAICore(new HostRuntimeEndpoint(configuredUrl.TrimEnd('/'), hostToken), checkpointsRoot)
    .AddPeonyAIAgentAdapters();

WebApplication app = builder.Build();
await app.Services.GetRequiredService<AgentService>().InitializeAsync().ConfigureAwait(false);
await app.Services.GetRequiredService<AgentRuntimeInstaller>().LoadPreferredExecutablesAsync().ConfigureAwait(false);
app.UseCors("local-electron");

if (!string.IsNullOrWhiteSpace(hostToken))
{
    app.UseMiddleware<HostTokenAuthenticationMiddleware>(hostToken);
}

app.UseWhen(static context => context.Request.Path.StartsWithSegments("/api")
    && context.GetEndpoint()?.Metadata.GetMetadata<SkipRestErrorHandlingAttribute>() is null, branch =>
{
    branch.UseRequestLocalization();
    branch.UseExceptionHandler(static handler => handler.Run(static context =>
        ApiProblemDetailsFactory.WriteInternalErrorAsync(context)));
});

app.MapControllers();

await app.RunAsync().ConfigureAwait(false);
