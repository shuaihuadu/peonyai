// Copyright (c) ShuaiHua Du. All rights reserved.

using PeonyAI.Api.Extensions;
using PeonyAI.Api.Middleware;

WebApplicationBuilder builder = WebApplication.CreateBuilder(args);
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

PeonySqliteStore sqliteStore = new(databasePath);
await sqliteStore.InitializeAsync().ConfigureAwait(false);

builder.Services
    .AddPeonyAIWebApi()
    .AddPeonyAIStorage(sqliteStore)
    .AddPeonyAICore(new HostRuntimeEndpoint(configuredUrl.TrimEnd('/'), hostToken), checkpointsRoot)
    .AddPeonyAIAgentAdapters();

WebApplication app = builder.Build();
await app.Services.GetRequiredService<AgentRuntimeInstaller>().LoadPreferredExecutablesAsync().ConfigureAwait(false);
app.UseCors("local-electron");

if (!string.IsNullOrWhiteSpace(hostToken))
{
    app.UseMiddleware<HostTokenAuthenticationMiddleware>(hostToken);
}

app.MapControllers();

await app.RunAsync().ConfigureAwait(false);
