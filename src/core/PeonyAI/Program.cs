// Copyright (c) ShuaiHua Du. All rights reserved.

using Microsoft.AspNetCore.Mvc;
using Microsoft.Data.Sqlite;
using PeonyAI;
using System.Diagnostics;

WebApplicationBuilder builder = WebApplication.CreateBuilder(args);
builder.WebHost.UseUrls("http://127.0.0.1:7845");

string dataDirectory = builder.Configuration["PeonyAI:DataDirectory"]
    ?? Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.ApplicationData), "PeonyAI");
Directory.CreateDirectory(dataDirectory);
string databasePath = Path.Combine(dataDirectory, "peonyai.db");
string connectionString = new SqliteConnectionStringBuilder
{
    DataSource = databasePath,
}.ToString();

await InitializeDatabaseAsync(connectionString).ConfigureAwait(false);

builder.Services.AddSingleton(new RuntimeRegistry());
builder.Services.AddCors(options =>
{
    options.AddPolicy("local-electron", policy => policy
        .WithOrigins("http://localhost:6888", "http://127.0.0.1:6888")
        .AllowAnyHeader()
        .AllowAnyMethod());
});

WebApplication app = builder.Build();
app.UseCors("local-electron");

app.MapGet("/healthz", () => Results.Ok(new
{
    status = "healthy",
    runtime = "local",
    database = databasePath,
}));

app.MapGet("/api/runtimes", (RuntimeRegistry runtimes) => Results.Ok(runtimes.GetAvailable()));

app.MapPost("/api/runtimes/{runtimeId}/select", (string runtimeId, RuntimeRegistry runtimes) =>
{
    bool selected = runtimes.Select(runtimeId);
    return selected ? Results.Ok(runtimes.GetSelected()) : Results.NotFound(new { error = $"Unknown runtime: {runtimeId}" });
});

app.MapGet("/api/workspaces", async () =>
{
    List<WorkspaceResponse> workspaces = await ListWorkspacesAsync(connectionString).ConfigureAwait(false);
    return Results.Ok(workspaces);
});

app.MapPost("/api/workspaces", async ([FromBody] CreateWorkspaceRequest request) =>
{
    if (string.IsNullOrWhiteSpace(request.Path))
    {
        return Results.BadRequest(new { error = "Workspace path is required." });
    }

    string fullPath = Path.GetFullPath(request.Path);
    if (!Directory.Exists(fullPath))
    {
        return Results.BadRequest(new { error = "Workspace directory does not exist." });
    }

    WorkspaceResponse workspace = await CreateWorkspaceAsync(connectionString, fullPath).ConfigureAwait(false);
    return Results.Created($"/api/workspaces/{workspace.Id}", workspace);
});

app.MapGet("/api/workspaces/{workspaceId}/tasks", async (Guid workspaceId) =>
{
    List<TaskResponse> tasks = await ListTasksAsync(connectionString, workspaceId).ConfigureAwait(false);
    return Results.Ok(tasks);
});

app.MapPost("/api/workspaces/{workspaceId}/tasks", async (Guid workspaceId, [FromBody] CreateTaskRequest request, RuntimeRegistry runtimes) =>
{
    if (string.IsNullOrWhiteSpace(request.Prompt))
    {
        return Results.BadRequest(new { error = "Task prompt is required." });
    }

    WorkspaceResponse? workspace = await GetWorkspaceAsync(connectionString, workspaceId).ConfigureAwait(false);
    if (workspace is null)
    {
        return Results.NotFound(new { error = "Workspace not found." });
    }

    RuntimeDescriptor runtime = runtimes.GetSelected();
    TaskResponse task = await CreateTaskAsync(connectionString, workspaceId, request.Prompt, runtime.Id).ConfigureAwait(false);

    _ = ExecuteTaskAsync(connectionString, task, workspace.Path, runtime);

    return Results.Accepted($"/api/tasks/{task.Id}", task);
});

app.MapGet("/api/tasks/{taskId}", async (Guid taskId) =>
{
    TaskResponse? task = await GetTaskAsync(connectionString, taskId).ConfigureAwait(false);
    return task is null ? Results.NotFound() : Results.Ok(task);
});

await app.RunAsync().ConfigureAwait(false);

static async Task InitializeDatabaseAsync(string connectionString)
{
    await using SqliteConnection connection = new(connectionString);
    await connection.OpenAsync().ConfigureAwait(false);

    await using SqliteCommand command = connection.CreateCommand();
    command.CommandText = """
        CREATE TABLE IF NOT EXISTS workspaces (
            id TEXT PRIMARY KEY,
            path TEXT NOT NULL UNIQUE,
            name TEXT NOT NULL,
            created_at TEXT NOT NULL,
            updated_at TEXT NOT NULL
        );

        CREATE TABLE IF NOT EXISTS tasks (
            id TEXT PRIMARY KEY,
            workspace_id TEXT NOT NULL,
            prompt TEXT NOT NULL,
            status TEXT NOT NULL,
            output TEXT NOT NULL,
            runtime_id TEXT NOT NULL,
            created_at TEXT NOT NULL,
            updated_at TEXT NOT NULL,
            FOREIGN KEY (workspace_id) REFERENCES workspaces(id)
        );
        """;
    await command.ExecuteNonQueryAsync().ConfigureAwait(false);
}

static async Task<List<WorkspaceResponse>> ListWorkspacesAsync(string connectionString)
{
    List<WorkspaceResponse> result = [];
    await using SqliteConnection connection = new(connectionString);
    await connection.OpenAsync().ConfigureAwait(false);
    await using SqliteCommand command = connection.CreateCommand();
    command.CommandText = "SELECT id, path, name, created_at, updated_at FROM workspaces ORDER BY updated_at DESC";
    await using SqliteDataReader reader = await command.ExecuteReaderAsync().ConfigureAwait(false);

    while (await reader.ReadAsync().ConfigureAwait(false))
    {
        result.Add(ReadWorkspace(reader));
    }

    return result;
}

static async Task<WorkspaceResponse?> GetWorkspaceAsync(string connectionString, Guid workspaceId)
{
    await using SqliteConnection connection = new(connectionString);
    await connection.OpenAsync().ConfigureAwait(false);
    await using SqliteCommand command = connection.CreateCommand();
    command.CommandText = "SELECT id, path, name, created_at, updated_at FROM workspaces WHERE id = $id";
    command.Parameters.AddWithValue("$id", workspaceId.ToString("D"));
    await using SqliteDataReader reader = await command.ExecuteReaderAsync().ConfigureAwait(false);
    return await reader.ReadAsync().ConfigureAwait(false) ? ReadWorkspace(reader) : null;
}

static async Task<WorkspaceResponse> CreateWorkspaceAsync(string connectionString, string path)
{
    WorkspaceResponse workspace = new(
        Guid.CreateVersion7(),
        Path.GetFileName(path.TrimEnd(Path.DirectorySeparatorChar)),
        path,
        DateTimeOffset.UtcNow,
        DateTimeOffset.UtcNow);

    await using SqliteConnection connection = new(connectionString);
    await connection.OpenAsync().ConfigureAwait(false);
    await using SqliteCommand command = connection.CreateCommand();
    command.CommandText = """
        INSERT INTO workspaces (id, path, name, created_at, updated_at)
        VALUES ($id, $path, $name, $created, $updated)
        ON CONFLICT(path) DO UPDATE SET name = excluded.name, updated_at = excluded.updated_at
        RETURNING id, path, name, created_at, updated_at
        """;
    command.Parameters.AddWithValue("$id", workspace.Id.ToString("D"));
    command.Parameters.AddWithValue("$path", path);
    command.Parameters.AddWithValue("$name", workspace.Name);
    command.Parameters.AddWithValue("$created", workspace.CreatedAt.ToString("O"));
    command.Parameters.AddWithValue("$updated", workspace.UpdatedAt.ToString("O"));

    await using SqliteDataReader reader = await command.ExecuteReaderAsync().ConfigureAwait(false);
    if (await reader.ReadAsync().ConfigureAwait(false))
    {
        return ReadWorkspace(reader);
    }

    return workspace;
}

static async Task<List<TaskResponse>> ListTasksAsync(string connectionString, Guid workspaceId)
{
    List<TaskResponse> result = [];
    await using SqliteConnection connection = new(connectionString);
    await connection.OpenAsync().ConfigureAwait(false);
    await using SqliteCommand command = connection.CreateCommand();
    command.CommandText = "SELECT id, workspace_id, prompt, status, output, runtime_id, created_at, updated_at FROM tasks WHERE workspace_id = $workspace ORDER BY created_at DESC";
    command.Parameters.AddWithValue("$workspace", workspaceId.ToString("D"));
    await using SqliteDataReader reader = await command.ExecuteReaderAsync().ConfigureAwait(false);

    while (await reader.ReadAsync().ConfigureAwait(false))
    {
        result.Add(ReadTask(reader));
    }

    return result;
}

static async Task<TaskResponse> CreateTaskAsync(string connectionString, Guid workspaceId, string prompt, string runtimeId)
{
    TaskResponse task = new(Guid.CreateVersion7(), workspaceId, prompt, "running", string.Empty, runtimeId, DateTimeOffset.UtcNow, DateTimeOffset.UtcNow);

    await using SqliteConnection connection = new(connectionString);
    await connection.OpenAsync().ConfigureAwait(false);
    await using SqliteCommand command = connection.CreateCommand();
    command.CommandText = """
        INSERT INTO tasks (id, workspace_id, prompt, status, output, runtime_id, created_at, updated_at)
        VALUES ($id, $workspace, $prompt, $status, $output, $runtime, $created, $updated)
        """;
    command.Parameters.AddWithValue("$id", task.Id.ToString("D"));
    command.Parameters.AddWithValue("$workspace", workspaceId.ToString("D"));
    command.Parameters.AddWithValue("$prompt", task.Prompt);
    command.Parameters.AddWithValue("$status", task.Status);
    command.Parameters.AddWithValue("$output", task.Output);
    command.Parameters.AddWithValue("$runtime", task.RuntimeId);
    command.Parameters.AddWithValue("$created", task.CreatedAt.ToString("O"));
    command.Parameters.AddWithValue("$updated", task.UpdatedAt.ToString("O"));
    await command.ExecuteNonQueryAsync().ConfigureAwait(false);

    return task;
}

static async Task<TaskResponse?> GetTaskAsync(string connectionString, Guid taskId)
{
    await using SqliteConnection connection = new(connectionString);
    await connection.OpenAsync().ConfigureAwait(false);
    await using SqliteCommand command = connection.CreateCommand();
    command.CommandText = "SELECT id, workspace_id, prompt, status, output, runtime_id, created_at, updated_at FROM tasks WHERE id = $id";
    command.Parameters.AddWithValue("$id", taskId.ToString("D"));
    await using SqliteDataReader reader = await command.ExecuteReaderAsync().ConfigureAwait(false);
    return await reader.ReadAsync().ConfigureAwait(false) ? ReadTask(reader) : null;
}

static async Task ExecuteTaskAsync(string connectionString, TaskResponse task, string workspacePath, RuntimeDescriptor runtime)
{
    string output;
    string status;

    if (runtime.Id == "maf")
    {
        output = "MAF runtime selected. Configure a local model endpoint to execute tasks.";
        status = "waiting";
    }
    else if (runtime.Id == "codex" || runtime.Id == "claude")
    {
        (status, output) = await RunCliRuntimeAsync(runtime, workspacePath, task.Prompt).ConfigureAwait(false);
    }
    else
    {
        output = "Runtime is not installed or not supported yet.";
        status = "failed";
    }

    await using SqliteConnection connection = new(connectionString);
    await connection.OpenAsync().ConfigureAwait(false);
    await using SqliteCommand command = connection.CreateCommand();
    command.CommandText = "UPDATE tasks SET status = $status, output = $output, runtime_id = $runtime, updated_at = $updated WHERE id = $id";
    command.Parameters.AddWithValue("$status", status);
    command.Parameters.AddWithValue("$output", output);
    command.Parameters.AddWithValue("$runtime", runtime.Id);
    command.Parameters.AddWithValue("$updated", DateTimeOffset.UtcNow.ToString("O"));
    command.Parameters.AddWithValue("$id", task.Id.ToString("D"));
    await command.ExecuteNonQueryAsync().ConfigureAwait(false);
}

static async Task<(string Status, string Output)> RunCliRuntimeAsync(RuntimeDescriptor runtime, string workspacePath, string prompt)
{
    if (string.IsNullOrWhiteSpace(runtime.Command))
    {
        return ("failed", "Runtime command is not configured.");
    }

    ProcessStartInfo startInfo = new()
    {
        FileName = runtime.Command,
        WorkingDirectory = workspacePath,
        RedirectStandardOutput = true,
        RedirectStandardError = true,
        UseShellExecute = false,
        CreateNoWindow = true,
    };

    foreach (string argument in runtime.Arguments)
    {
        startInfo.ArgumentList.Add(argument);
    }

    startInfo.ArgumentList.Add(prompt);

    try
    {
        using Process process = new() { StartInfo = startInfo };
        if (!process.Start())
        {
            return ("failed", "Runtime process could not start.");
        }

        Task<string> standardOutput = process.StandardOutput.ReadToEndAsync();
        Task<string> standardError = process.StandardError.ReadToEndAsync();
        using CancellationTokenSource timeout = new(TimeSpan.FromMinutes(5));

        try
        {
            await process.WaitForExitAsync(timeout.Token).ConfigureAwait(false);
        }
        catch (OperationCanceledException)
        {
            process.Kill(entireProcessTree: true);
            return ("failed", "Runtime timed out after 5 minutes.");
        }

        string output = await standardOutput.ConfigureAwait(false);
        string error = await standardError.ConfigureAwait(false);

        if (process.ExitCode == 0)
        {
            return ("completed", string.IsNullOrWhiteSpace(output) ? error : output);
        }

        return ("failed", string.IsNullOrWhiteSpace(error) ? $"Runtime exited with code {process.ExitCode}." : error);
    }
    catch (Exception exception)
    {
        return ("failed", $"Runtime could not start: {exception.Message}");
    }
}

static WorkspaceResponse ReadWorkspace(SqliteDataReader reader) => new(
    Guid.Parse(reader.GetString(0)),
    reader.GetString(2),
    reader.GetString(1),
    DateTimeOffset.Parse(reader.GetString(3)),
    DateTimeOffset.Parse(reader.GetString(4)));

static TaskResponse ReadTask(SqliteDataReader reader) => new(
    Guid.Parse(reader.GetString(0)),
    Guid.Parse(reader.GetString(1)),
    reader.GetString(2),
    reader.GetString(3),
    reader.GetString(4),
    reader.GetString(5),
    DateTimeOffset.Parse(reader.GetString(6)),
    DateTimeOffset.Parse(reader.GetString(7)));
