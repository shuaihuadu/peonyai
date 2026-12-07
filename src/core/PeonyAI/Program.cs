// Copyright (c) ShuaiHua Du. All rights reserved.

using System.Globalization;
using System.Text.Json;
using Microsoft.AspNetCore.Mvc;
using PeonyAI.Abstractions.Agents;
using PeonyAI.Abstractions.Approvals;
using PeonyAI.Abstractions.Extensions;
using PeonyAI.Abstractions.Folders;
using PeonyAI.Abstractions.Models;
using PeonyAI.Abstractions.Profiles;
using PeonyAI.Abstractions.Tools;
using PeonyAI.Agents;
using PeonyAI.Antigravity;
using PeonyAI.Approvals;
using PeonyAI.ClaudeCode;
using PeonyAI.Codex;
using PeonyAI.Endpoints.Requests;
using PeonyAI.Execution;
using PeonyAI.Extensions;
using PeonyAI.GithubCopilot;
using PeonyAI.Models;
using PeonyAI.PiAgent;
using PeonyAI.Scheduling;
using PeonyAI.Storage;
using PeonyAI.Tools;

WebApplicationBuilder builder = WebApplication.CreateBuilder(args);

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
builder.Services.AddSingleton(sqliteStore);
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
        if (context.Request.Path.Equals("/healthz", StringComparison.OrdinalIgnoreCase))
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

app.MapPost("/compat/anthropic/{providerId}/v1/messages", (
    string providerId,
    HttpContext httpContext,
    AnthropicMessagesBridge bridge,
    CancellationToken ct) =>
    bridge.HandleMessagesAsync(providerId, httpContext, ct));

app.MapPost("/compat/anthropic/{providerId}/v1/messages/count_tokens", (
    HttpContext httpContext,
    CancellationToken ct) =>
    AnthropicMessagesBridge.HandleCountTokensAsync(httpContext, ct));

app.MapGet("/healthz", () => Results.Ok(new
{
    status = "healthy",
    database = sqliteStore.DatabasePath,
}));

app.MapGet("/api/agents", async (AgentRegistry registry, PeonySqliteStore store, CancellationToken ct) =>
{
    IReadOnlyList<RegisteredAgentStatus> adapters = await registry.GetStatusesAsync(ct).ConfigureAwait(false);
    IReadOnlyList<CustomAgentDefinition> customAgents = await store.ListCustomAgentsAsync(ct).ConfigureAwait(false);
    return Results.Ok(new { adapters, customAgents });
});

app.MapPost("/api/agents/{id}/install", async (string id, AgentRuntimeInstaller installer, CancellationToken ct) =>
{
    AgentInstallResult result = await installer.InstallLatestAsync(id, ct).ConfigureAwait(false);
    return Results.Ok(result);
});

app.MapGet("/api/agents/updates", async (AgentRegistry registry, AgentRuntimeInstaller installer, CancellationToken ct) =>
{
    IReadOnlyList<RegisteredAgentStatus> adapters = await registry.GetStatusesAsync(ct).ConfigureAwait(false);
    IReadOnlyDictionary<string, AgentUpdateInfo> updates = await installer.CheckUpdatesAsync(adapters, ct).ConfigureAwait(false);
    return Results.Ok(updates);
});

app.MapGet("/api/settings/workspace", async (PeonySqliteStore store, CancellationToken ct) =>
{
    string? raw = await store.GetSettingAsync("default_workspace", ct).ConfigureAwait(false);
    if (string.IsNullOrWhiteSpace(raw))
    {
        return Results.Ok(new { defaultFolderId = (Guid?)null, defaultFolderPath = (string?)null, defaultFolderName = (string?)null });
    }

    try
    {
        using JsonDocument doc = JsonDocument.Parse(raw);
        string? folderIdStr = doc.RootElement.TryGetProperty("folderId", out JsonElement idProp) ? idProp.GetString() : null;
        if (Guid.TryParse(folderIdStr, out Guid folderId))
        {
            FolderInfo? folder = await store.GetFolderAsync(folderId, ct).ConfigureAwait(false);
            if (folder is not null && Directory.Exists(folder.Path))
            {
                return Results.Ok(new { defaultFolderId = (Guid?)folder.Id, defaultFolderPath = folder.Path, defaultFolderName = folder.Name });
            }
        }

        string? savedPath = doc.RootElement.TryGetProperty("path", out JsonElement pathProp) ? pathProp.GetString() : null;
        if (!string.IsNullOrWhiteSpace(savedPath) && Directory.Exists(savedPath))
        {
            FolderInfo ensured = await store.UpsertFolderAsync(Path.GetFullPath(savedPath), null, ct).ConfigureAwait(false);
            return Results.Ok(new { defaultFolderId = (Guid?)ensured.Id, defaultFolderPath = ensured.Path, defaultFolderName = ensured.Name });
        }
    }
    catch (JsonException)
    {
        // Ignore malformed workspace setting.
    }

    return Results.Ok(new { defaultFolderId = (Guid?)null, defaultFolderPath = (string?)null, defaultFolderName = (string?)null });
});

app.MapPut("/api/settings/workspace", async ([FromBody] SetDefaultWorkspaceRequest request, PeonySqliteStore store, CancellationToken ct) =>
{
    if (string.IsNullOrWhiteSpace(request.Path))
    {
        await store.SetSettingAsync("default_workspace", "{}", ct).ConfigureAwait(false);
        return Results.Ok(new { defaultFolderId = (Guid?)null, defaultFolderPath = (string?)null, defaultFolderName = (string?)null });
    }

    string fullPath = Path.GetFullPath(request.Path.Trim());
    if (!Directory.Exists(fullPath))
    {
        return Results.BadRequest(new { error = "Target directory does not exist." });
    }

    FolderInfo folder = await store.UpsertFolderAsync(fullPath, null, ct).ConfigureAwait(false);
    string payload = JsonSerializer.Serialize(new { folderId = folder.Id.ToString("D"), path = folder.Path });
    await store.SetSettingAsync("default_workspace", payload, ct).ConfigureAwait(false);
    return Results.Ok(new { defaultFolderId = (Guid?)folder.Id, defaultFolderPath = folder.Path, defaultFolderName = folder.Name });
});

app.MapGet("/api/settings/environments", async (RuntimeEnvironmentService envService, CancellationToken ct) =>
    Results.Ok(await envService.DetectAllAsync(ct).ConfigureAwait(false)));

app.MapPut("/api/settings/environments/{id}", async (
    string id,
    [FromBody] SetRuntimePathRequest request,
    RuntimeEnvironmentService envService,
    CancellationToken ct) =>
{
    RuntimeEnvironmentStatus? updated = await envService.SetCustomPathAsync(id, request.Path, ct).ConfigureAwait(false);
    return updated is null ? Results.NotFound() : Results.Ok(updated);
});

app.MapPost("/api/settings/environments/{id}/install", async (
    string id,
    RuntimeEnvironmentService envService,
    CancellationToken ct) =>
{
    RuntimeInstallResult result = await envService.InstallAsync(id, ct).ConfigureAwait(false);
    return Results.Ok(result);
});

app.MapPost("/api/agents/custom", async ([FromBody] CustomAgentDefinition definition, PeonySqliteStore store, CancellationToken ct) =>
{
    if (string.IsNullOrWhiteSpace(definition.Name))
    {
        return Results.BadRequest(new { error = "Agent name is required." });
    }

    CustomAgentDefinition normalized = string.IsNullOrWhiteSpace(definition.Id)
        ? definition with { Id = $"custom-{Guid.CreateVersion7():N}" }
        : definition;
    CustomAgentDefinition saved = await store.UpsertCustomAgentAsync(normalized, ct).ConfigureAwait(false);
    return Results.Ok(saved);
});

app.MapPut("/api/agents/custom/{id}", async (string id, [FromBody] CustomAgentDefinition definition, PeonySqliteStore store, CancellationToken ct) =>
{
    CustomAgentDefinition saved = await store.UpsertCustomAgentAsync(definition with { Id = id }, ct).ConfigureAwait(false);
    return Results.Ok(saved);
});

app.MapDelete("/api/agents/custom/{id}", async (string id, PeonySqliteStore store, CancellationToken ct) =>
{
    bool deleted = await store.DeleteCustomAgentAsync(id, ct).ConfigureAwait(false);
    return deleted ? Results.NoContent() : Results.NotFound();
});

app.MapGet("/api/profiles", async (PeonySqliteStore store, CancellationToken ct) =>
    Results.Ok(await store.ListProfilesAsync(ct).ConfigureAwait(false)));

app.MapPut("/api/profiles/{id}", async (string id, [FromBody] UserProfile profile, PeonySqliteStore store, CancellationToken ct) =>
{
    UserProfile saved = await store.UpsertProfileAsync(profile with { Id = id }, ct).ConfigureAwait(false);
    return Results.Ok(saved);
});

app.MapGet("/api/models/providers", async (PeonySqliteStore store, CancellationToken ct) =>
    Results.Ok(await store.ListModelProvidersAsync(ct).ConfigureAwait(false)));

app.MapPost("/api/models/providers", async ([FromBody] ModelProviderConfig config, PeonySqliteStore store, CancellationToken ct) =>
{
    ModelProviderConfig normalized = string.IsNullOrWhiteSpace(config.Id)
        ? config with { Id = $"provider-{Guid.CreateVersion7():N}" }
        : config;
    ModelProviderConfig saved = await store.UpsertModelProviderAsync(normalized, ct).ConfigureAwait(false);
    return Results.Ok(saved);
});

app.MapPut("/api/models/providers/{id}", async (string id, [FromBody] ModelProviderConfig config, PeonySqliteStore store, CancellationToken ct) =>
{
    ModelProviderConfig saved = await store.UpsertModelProviderAsync(config with { Id = id }, ct).ConfigureAwait(false);
    return Results.Ok(saved);
});

app.MapDelete("/api/models/providers/{id}", async (string id, PeonySqliteStore store, IModelSecretStore secrets, CancellationToken ct) =>
{
    secrets.SetSecret(id, null);
    bool deleted = await store.DeleteModelProviderAsync(id, ct).ConfigureAwait(false);
    return deleted ? Results.NoContent() : Results.NotFound();
});

app.MapPut("/api/models/providers/{id}/secret", (string id, [FromBody] SetModelSecretRequest request, IModelSecretStore secrets) =>
{
    secrets.SetSecret(id, request.ApiKey);
    return Results.Ok(new { providerId = id, hasSecret = secrets.HasSecret(id) });
});

app.MapPost("/api/models/providers/{id}/test", async (string id, PeonySqliteStore store, ChatClientFactory factory, CancellationToken ct) =>
{
    IReadOnlyList<ModelProviderConfig> providers = await store.ListModelProvidersAsync(ct).ConfigureAwait(false);
    ModelProviderConfig? config = providers.FirstOrDefault(p => string.Equals(p.Id, id, StringComparison.OrdinalIgnoreCase));
    if (config is null)
    {
        return Results.NotFound();
    }

    ModelConnectionTestResult result = await factory.TestConnectionAsync(config, ct).ConfigureAwait(false);
    return Results.Ok(result);
});

app.MapGet("/api/folders", async (PeonySqliteStore store, CancellationToken ct) =>
    Results.Ok(await store.ListFoldersAsync(ct).ConfigureAwait(false)));

app.MapPost("/api/folders", async ([FromBody] CreateFolderRequest request, PeonySqliteStore store, CancellationToken ct) =>
{
    if (string.IsNullOrWhiteSpace(request.Path))
    {
        return Results.BadRequest(new { error = "Folder path is required." });
    }

    string fullPath = Path.GetFullPath(request.Path);
    if (!Directory.Exists(fullPath))
    {
        return Results.BadRequest(new { error = "Target directory does not exist." });
    }

    FolderInfo folder = await store.UpsertFolderAsync(fullPath, request.Name, ct).ConfigureAwait(false);
    return Results.Created($"/api/folders/{folder.Id}", folder);
});

app.MapDelete("/api/folders/{id:guid}", async (Guid id, PeonySqliteStore store, CancellationToken ct) =>
{
    bool deleted = await store.DeleteFolderAsync(id, ct).ConfigureAwait(false);
    return deleted ? Results.NoContent() : Results.NotFound();
});

app.MapGet("/api/folders/{id:guid}/files", async (Guid id, PeonySqliteStore store, CancellationToken ct) =>
{
    FolderInfo? folder = await store.GetFolderAsync(id, ct).ConfigureAwait(false);
    if (folder is null || !Directory.Exists(folder.Path))
    {
        return Results.NotFound();
    }

    List<string> files = Directory.EnumerateFiles(folder.Path, "*", SearchOption.TopDirectoryOnly)
        .Select(static f => Path.GetFileName(f))
        .OrderBy(static name => name, StringComparer.OrdinalIgnoreCase)
        .Take(200)
        .ToList();
    return Results.Ok(files);
});

app.MapGet("/api/tasks", async (PeonySqliteStore store, CancellationToken ct) =>
    Results.Ok(await store.ListTasksAsync(ct).ConfigureAwait(false)));

app.MapGet("/api/tasks/{id:guid}", async (Guid id, PeonySqliteStore store, CancellationToken ct) =>
{
    TaskRecord? task = await store.GetTaskAsync(id, ct).ConfigureAwait(false);
    return task is null ? Results.NotFound() : Results.Ok(task);
});

app.MapPost("/api/tasks", async (
    [FromBody] CreateTaskRequest request,
    PeonySqliteStore store,
    TaskExecutionCoordinator coordinator,
    CancellationToken ct) =>
{
    if (string.IsNullOrWhiteSpace(request.Prompt))
    {
        return Results.BadRequest(new { error = "Prompt is required." });
    }

    FolderInfo? folder = await store.GetFolderAsync(request.FolderId, ct).ConfigureAwait(false);
    if (folder is null)
    {
        return Results.NotFound(new { error = "Folder not found." });
    }

    string agentId = string.IsNullOrWhiteSpace(request.AgentId) ? "peony" : request.AgentId.Trim();
    string title = request.Prompt.Length > 32 ? request.Prompt[..32] : request.Prompt;
    TaskRecord task = await store.CreateTaskAsync(folder.Id, title, agentId, request.ExecutionMode, ct).ConfigureAwait(false);

    IReadOnlyList<UserProfile> profiles = await store.ListProfilesAsync(ct).ConfigureAwait(false);
    UserProfile? activeProfile = profiles.FirstOrDefault(static p => p.IsActive) ?? profiles.FirstOrDefault();
    string? profileContext = activeProfile is null
        ? null
        : $"{activeProfile.Name} ({activeProfile.Role}, tone={activeProfile.Tone}): {activeProfile.Bio}";

    IReadOnlyList<CustomAgentDefinition> customAgents = await store.ListCustomAgentsAsync(ct).ConfigureAwait(false);
    CustomAgentDefinition? customAgent = customAgents.FirstOrDefault(a => string.Equals(a.Id, agentId, StringComparison.OrdinalIgnoreCase));

    AgentRunRequest runRequest = new(
        task.Id,
        folder.Path,
        request.Prompt,
        request.ExecutionMode,
        request.ModelProviderId ?? customAgent?.ModelProviderId,
        request.ModelId ?? customAgent?.ModelId,
        customAgent,
        profileContext,
        null,
        request.ContextFiles);

    coordinator.StartRun(runRequest, customAgent is not null ? "peony" : agentId);
    return Results.Accepted($"/api/tasks/{task.Id}", task);
});

app.MapPost("/api/tasks/{id:guid}/messages", async (
    Guid id,
    [FromBody] SendTaskMessageRequest request,
    PeonySqliteStore store,
    TaskExecutionCoordinator coordinator,
    CancellationToken ct) =>
{
    if (string.IsNullOrWhiteSpace(request.Prompt))
    {
        return Results.BadRequest(new { error = "Prompt is required." });
    }

    TaskRecord? task = await store.GetTaskAsync(id, ct).ConfigureAwait(false);
    if (task is null)
    {
        return Results.NotFound();
    }

    FolderInfo? folder = await store.GetFolderAsync(task.FolderId, ct).ConfigureAwait(false);
    if (folder is null)
    {
        return Results.NotFound(new { error = "Folder not found." });
    }

    AgentRunRequest runRequest = new(
        task.Id,
        folder.Path,
        request.Prompt,
        task.ExecutionMode,
        ExternalSessionId: task.ExternalSessionId,
        ContextFiles: request.ContextFiles);

    coordinator.StartRun(runRequest, task.AgentId);
    return Results.Accepted($"/api/tasks/{task.Id}", task);
});

app.MapPost("/api/tasks/{id:guid}/cancel", (Guid id, TaskExecutionCoordinator coordinator) =>
{
    bool cancelled = coordinator.Cancel(id);
    return cancelled ? Results.Ok(new { cancelled = true }) : Results.NotFound();
});

app.MapGet("/api/tasks/{id:guid}/events", async (
    Guid id,
    long? afterSeq,
    HttpContext httpContext,
    TaskExecutionCoordinator coordinator,
    CancellationToken ct) =>
{
    httpContext.Response.Headers.ContentType = "text/event-stream";
    httpContext.Response.Headers.CacheControl = "no-cache";

    await foreach (TaskEventRecord evt in coordinator.SubscribeAsync(id, afterSeq ?? 0, ct).ConfigureAwait(false))
    {
        string line = $"id: {evt.Seq.ToString(CultureInfo.InvariantCulture)}\nevent: {evt.EventType}\ndata: {evt.PayloadJson}\n\n";
        await httpContext.Response.WriteAsync(line, ct).ConfigureAwait(false);
        await httpContext.Response.Body.FlushAsync(ct).ConfigureAwait(false);
    }
});

app.MapGet("/api/tasks/{id:guid}/changes", async (Guid id, PeonySqliteStore store, CancellationToken ct) =>
    Results.Ok(await store.ListFileChangesAsync(id, ct).ConfigureAwait(false)));

app.MapPost("/api/tasks/{id:guid}/restore", async (
    Guid id,
    [FromBody] RestoreTaskChangesRequest? request,
    PeonySqliteStore store,
    FileGuardService fileGuard,
    CancellationToken ct) =>
{
    TaskRecord? task = await store.GetTaskAsync(id, ct).ConfigureAwait(false);
    if (task is null)
    {
        return Results.NotFound();
    }

    FolderInfo? folder = await store.GetFolderAsync(task.FolderId, ct).ConfigureAwait(false);
    if (folder is null)
    {
        return Results.NotFound(new { error = "Folder not found." });
    }

    int restored = await fileGuard.RestoreAsync(id, folder.Path, request?.ChangeId, ct).ConfigureAwait(false);
    return Results.Ok(new { restored });
});

app.MapPost("/api/approvals/{approvalId:guid}", (Guid approvalId, [FromBody] ApprovalDecision decision, IApprovalBroker broker) =>
{
    bool resolved = broker.SubmitDecision(approvalId, decision);
    return resolved ? Results.Ok(new { resolved = true }) : Results.NotFound();
});

app.MapGet("/api/tools", (BuiltInToolRegistry registry) => Results.Ok(registry.ListTools()));

app.MapPatch("/api/tools/{id}", (string id, [FromBody] ToggleEnabledRequest request, BuiltInToolRegistry registry) =>
{
    BuiltInToolDescriptor? updated = registry.SetEnabled(id, request.Enabled);
    return updated is null ? Results.NotFound() : Results.Ok(updated);
});

app.MapGet("/api/skills", async (SkillDirectoryScanner scanner, CancellationToken ct) =>
    Results.Ok(await scanner.ScanAsync(ct).ConfigureAwait(false)));

app.MapPost("/api/skills/rescan", async (SkillDirectoryScanner scanner, CancellationToken ct) =>
    Results.Ok(await scanner.ScanAsync(ct).ConfigureAwait(false)));

app.MapPatch("/api/skills/{id}", async (string id, [FromBody] ToggleEnabledRequest request, SkillDirectoryScanner scanner, CancellationToken ct) =>
{
    await scanner.SetSkillEnabledAsync(id, request.Enabled, ct).ConfigureAwait(false);
    return Results.NoContent();
});

app.MapGet("/api/skills/paths", async (PeonySqliteStore store, CancellationToken ct) =>
    Results.Ok(await store.ListSkillPathsAsync(ct).ConfigureAwait(false)));

app.MapPost("/api/skills/paths", async ([FromBody] AddSkillPathRequest request, PeonySqliteStore store, CancellationToken ct) =>
{
    if (string.IsNullOrWhiteSpace(request.Path))
    {
        return Results.BadRequest(new { error = "Skill path is required." });
    }

    SkillPathRecord saved = await store.AddSkillPathAsync(request.Path, ct).ConfigureAwait(false);
    return Results.Ok(saved);
});

app.MapPatch("/api/skills/paths/{id}", async (string id, [FromBody] ToggleEnabledRequest request, PeonySqliteStore store, CancellationToken ct) =>
{
    bool updated = await store.SetSkillPathEnabledAsync(id, request.Enabled, ct).ConfigureAwait(false);
    return updated ? Results.NoContent() : Results.NotFound();
});

app.MapDelete("/api/skills/paths/{id}", async (string id, PeonySqliteStore store, CancellationToken ct) =>
{
    bool deleted = await store.DeleteSkillPathAsync(id, ct).ConfigureAwait(false);
    return deleted ? Results.NoContent() : Results.NotFound();
});

app.MapGet("/api/mcp", async (PeonySqliteStore store, CancellationToken ct) =>
    Results.Ok(await store.ListMcpServersAsync(ct).ConfigureAwait(false)));

app.MapPost("/api/mcp", async ([FromBody] McpServerDefinition server, PeonySqliteStore store, CancellationToken ct) =>
{
    McpServerDefinition normalized = string.IsNullOrWhiteSpace(server.Id)
        ? server with { Id = $"mcp-{Guid.CreateVersion7():N}", CreatedAt = DateTimeOffset.UtcNow }
        : server;
    McpServerDefinition saved = await store.UpsertMcpServerAsync(normalized, ct).ConfigureAwait(false);
    return Results.Ok(saved);
});

app.MapDelete("/api/mcp/{id}", async (string id, PeonySqliteStore store, CancellationToken ct) =>
{
    bool deleted = await store.DeleteMcpServerAsync(id, ct).ConfigureAwait(false);
    return deleted ? Results.NoContent() : Results.NotFound();
});

app.MapPost("/api/mcp/{id}/test", async (string id, PeonySqliteStore store, McpClientManager manager, CancellationToken ct) =>
{
    IReadOnlyList<McpServerDefinition> servers = await store.ListMcpServersAsync(ct).ConfigureAwait(false);
    McpServerDefinition? server = servers.FirstOrDefault(s => string.Equals(s.Id, id, StringComparison.OrdinalIgnoreCase));
    if (server is null)
    {
        return Results.NotFound();
    }

    McpTestResult result = await manager.TestServerAsync(server, ct).ConfigureAwait(false);
    return Results.Ok(result);
});

app.MapGet("/api/schedules", async (PeonySqliteStore store, CancellationToken ct) =>
    Results.Ok(await store.ListSchedulesAsync(ct).ConfigureAwait(false)));

app.MapPost("/api/schedules", async ([FromBody] ScheduleDefinition schedule, PeonySqliteStore store, CancellationToken ct) =>
{
    ScheduleDefinition normalized = string.IsNullOrWhiteSpace(schedule.Id)
        ? schedule with { Id = $"sch-{Guid.CreateVersion7():N}" }
        : schedule;
    ScheduleDefinition saved = await store.UpsertScheduleAsync(normalized, ct).ConfigureAwait(false);
    return Results.Ok(saved);
});

app.MapDelete("/api/schedules/{id}", async (string id, PeonySqliteStore store, CancellationToken ct) =>
{
    bool deleted = await store.DeleteScheduleAsync(id, ct).ConfigureAwait(false);
    return deleted ? Results.NoContent() : Results.NotFound();
});

app.MapPost("/api/schedules/{id}/run", async (string id, PeonySqliteStore store, ScheduleExecutor executor, CancellationToken ct) =>
{
    IReadOnlyList<ScheduleDefinition> schedules = await store.ListSchedulesAsync(ct).ConfigureAwait(false);
    ScheduleDefinition? target = schedules.FirstOrDefault(s => string.Equals(s.Id, id, StringComparison.OrdinalIgnoreCase));
    if (target is null)
    {
        return Results.NotFound();
    }

    ScheduleRunRecord run = await executor.ExecuteAsync(target, ct).ConfigureAwait(false);
    return Results.Ok(run);
});

app.MapGet("/api/schedules/runs", async (PeonySqliteStore store, CancellationToken ct) =>
    Results.Ok(await store.ListScheduleRunsAsync(50, ct).ConfigureAwait(false)));

await app.RunAsync().ConfigureAwait(false);
