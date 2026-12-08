// Copyright (c) ShuaiHua Du. All rights reserved.

using System.Diagnostics;
using System.Globalization;
using System.Net;
using System.Text;
using System.Text.Json;
using Microsoft.Data.Sqlite;
using PeonyAI.Abstractions.Agents;
using PeonyAI.Abstractions.Folders;
using PeonyAI.Abstractions.Models;
using PeonyAI.Controllers;
using PeonyAI.Services;
using PeonyAI.Storage;

namespace PeonyAI.Tests;

[TestClass]
public sealed class WebApiIntegrationTests
{
    private readonly string _token = Guid.NewGuid().ToString("N");
    private string _directory = string.Empty;
    private Process? _host;
    private HttpClient _client = null!;

    [TestInitialize]
    public async Task InitializeAsync()
    {
        this._directory = Path.Combine(Path.GetTempPath(), $"peonyai-http-{Guid.NewGuid():N}");
        Directory.CreateDirectory(this._directory);
        string hostAssembly = typeof(HealthController).Assembly.Location;
        ProcessStartInfo startInfo = new("dotnet")
        {
            UseShellExecute = false,
            RedirectStandardOutput = true,
            RedirectStandardError = true,
            WorkingDirectory = Path.GetDirectoryName(hostAssembly)!,
        };
        startInfo.ArgumentList.Add(hostAssembly);
        startInfo.Environment["PEONYAI_HOST_URL"] = "http://127.0.0.1:0";
        startInfo.Environment["PEONYAI_DATA_DIR"] = this._directory;
        startInfo.Environment["PEONYAI_HOST_TOKEN"] = this._token;
        startInfo.Environment["DOTNET_ENVIRONMENT"] = "Production";
        startInfo.Environment["ASPNETCORE_ENVIRONMENT"] = "Production";
        startInfo.Environment["Logging__LogLevel__Microsoft.Hosting.Lifetime"] = "Information";
        TaskCompletionSource<Uri> listening = new(TaskCreationOptions.RunContinuationsAsynchronously);
        this._host = new Process { StartInfo = startInfo, EnableRaisingEvents = true };
        this._host.OutputDataReceived += (_, eventArgs) =>
        {
            const string Marker = "Now listening on: ";
            string? line = eventArgs.Data;
            int index = line?.IndexOf(Marker, StringComparison.Ordinal) ?? -1;
            if (index >= 0 && Uri.TryCreate(line![(index + Marker.Length)..].Trim(), UriKind.Absolute, out Uri? address))
            {
                listening.TrySetResult(address);
            }
        };
        this._host.Exited += (_, _) => listening.TrySetException(new InvalidOperationException("Host exited before listening."));
        try
        {
            Assert.IsTrue(this._host.Start());
            this._host.BeginOutputReadLine();
            _ = this._host.StandardError.ReadToEndAsync();
            Uri address = await listening.Task.WaitAsync(TimeSpan.FromSeconds(20)).ConfigureAwait(false);
            this._client = new HttpClient { BaseAddress = address, Timeout = TimeSpan.FromSeconds(15) };
            this._client.DefaultRequestHeaders.Add("X-PeonyAI-Token", this._token);
        }
        catch
        {
            await this.CleanupAsync().ConfigureAwait(false);
            throw;
        }
    }

    [TestCleanup]
    public async Task CleanupAsync()
    {
        this._client?.Dispose();
        if (this._host is not null)
        {
            if (!this._host.HasExited)
            {
                this._host.Kill(entireProcessTree: true);
            }

            await this._host.WaitForExitAsync().WaitAsync(TimeSpan.FromSeconds(10)).ConfigureAwait(false);
            this._host.Dispose();
            this._host = null;
        }

        if (Directory.Exists(this._directory))
        {
            using SqliteConnection poolKey = new(new SqliteConnectionStringBuilder
            {
                DataSource = Path.Combine(this._directory, "peonyai.db"),
                Mode = SqliteOpenMode.ReadWriteCreate,
            }.ToString());
            SqliteConnection.ClearPool(poolKey);
            Directory.Delete(this._directory, recursive: true);
        }
    }

    [TestMethod]
    public async Task Routes_PreserveAuthenticationValidationAndEmptyNotFoundAsync()
    {
        // Arrange
        using HttpClient anonymous = new() { BaseAddress = this._client.BaseAddress };
        string missingTask = $"/api/tasks/{Guid.NewGuid():D}";
        string[] listRoutes = ["/api/models/providers", "/api/profiles", "/api/folders", "/api/tasks", "/api/tools", "/api/skills/paths", "/api/mcp", "/api/schedules", "/api/schedules/runs"];

        // Act
        using HttpResponseMessage health = await anonymous.GetAsync("/health").ConfigureAwait(false);
        using HttpResponseMessage oldHealth = await this._client.GetAsync("/healthz").ConfigureAwait(false);
        using HttpResponseMessage unauthorized = await anonymous.GetAsync("/api/tasks").ConfigureAwait(false);
        using HttpResponseMessage blankPrompt = await this._client.PostAsJsonAsync("/api/tasks", new { prompt = " " }).ConfigureAwait(false);
        using StringContent malformedBody = new("{", Encoding.UTF8, "application/json");
        using HttpResponseMessage malformed = await this._client.PostAsync("/api/tasks", malformedBody).ConfigureAwait(false);
        using HttpResponseMessage missingBody = await this._client.PostAsync("/api/tasks", null).ConfigureAwait(false);
        using StringContent unsupportedBody = new("{}", Encoding.UTF8, "text/plain");
        using HttpResponseMessage unsupported = await this._client.PostAsync("/api/tasks", unsupportedBody).ConfigureAwait(false);
        using HttpResponseMessage missing = await this._client.GetAsync(missingTask).ConfigureAwait(false);
        using HttpResponseMessage restore = await this._client.PostAsync($"{missingTask}/restore", null).ConfigureAwait(false);

        // Assert
        Assert.AreSame(typeof(HealthController).Assembly, typeof(HostHealth).Assembly);
        Assert.AreSame(typeof(HealthController).Assembly, typeof(HostHealthService).Assembly);
        Assert.AreEqual(HttpStatusCode.OK, health.StatusCode);
        Assert.AreEqual(HttpStatusCode.NotFound, oldHealth.StatusCode);
        using JsonDocument healthJson = JsonDocument.Parse(await health.Content.ReadAsStringAsync().ConfigureAwait(false));
        Assert.AreEqual("healthy", healthJson.RootElement.GetProperty("status").GetString());
        Assert.AreEqual(HttpStatusCode.Unauthorized, unauthorized.StatusCode);
        Assert.AreEqual(HttpStatusCode.BadRequest, blankPrompt.StatusCode);
        Assert.AreEqual("{\"error\":\"Prompt is required.\"}", await blankPrompt.Content.ReadAsStringAsync().ConfigureAwait(false));
        Assert.AreEqual(HttpStatusCode.BadRequest, malformed.StatusCode);
        Assert.AreEqual(string.Empty, await malformed.Content.ReadAsStringAsync().ConfigureAwait(false));
        Assert.AreEqual(HttpStatusCode.BadRequest, missingBody.StatusCode);
        Assert.AreEqual(string.Empty, await missingBody.Content.ReadAsStringAsync().ConfigureAwait(false));
        Assert.AreEqual(HttpStatusCode.UnsupportedMediaType, unsupported.StatusCode);
        Assert.AreEqual(string.Empty, await unsupported.Content.ReadAsStringAsync().ConfigureAwait(false));
        Assert.AreEqual(HttpStatusCode.NotFound, missing.StatusCode);
        Assert.AreEqual(string.Empty, await missing.Content.ReadAsStringAsync().ConfigureAwait(false));
        Assert.AreEqual(HttpStatusCode.NotFound, restore.StatusCode);
        Assert.AreEqual(string.Empty, await restore.Content.ReadAsStringAsync().ConfigureAwait(false));
        foreach (string route in listRoutes)
        {
            using HttpResponseMessage response = await this._client.GetAsync(route).ConfigureAwait(false);
            Assert.AreEqual(HttpStatusCode.OK, response.StatusCode, route);
            using JsonDocument body = JsonDocument.Parse(await response.Content.ReadAsStringAsync().ConfigureAwait(false));
            Assert.AreEqual(JsonValueKind.Array, body.RootElement.ValueKind, route);
        }
    }

    [TestMethod]
    public async Task Actions_PreserveRouteIdsEnumsLocationsAndOptionalBodiesAsync()
    {
        // Arrange
        ModelProviderConfig provider = new("", "Test", ModelProviderKind.OpenAICompatible, "http://127.0.0.1:1", "test", false, DateTimeOffset.UtcNow);

        // Act
        using HttpResponseMessage createdProvider = await this._client.PostAsJsonAsync("/api/models/providers", provider).ConfigureAwait(false);
        ModelProviderConfig? savedProvider = await createdProvider.Content.ReadFromJsonAsync<ModelProviderConfig>().ConfigureAwait(false);
        Assert.IsNotNull(savedProvider);
        using HttpResponseMessage updatedProvider = await this._client.PutAsJsonAsync($"/api/models/providers/{savedProvider.Id}", provider with { Id = "ignored-body-id" }).ConfigureAwait(false);
        using HttpResponseMessage createdFolder = await this._client.PostAsJsonAsync("/api/folders", new { path = this._directory, name = "Test" }).ConfigureAwait(false);
        FolderInfo? folder = await createdFolder.Content.ReadFromJsonAsync<FolderInfo>().ConfigureAwait(false);
        Assert.IsNotNull(folder);
        using HttpResponseMessage createdTask = await this._client.PostAsJsonAsync("/api/tasks", new { folderId = folder.Id, prompt = "test" }).ConfigureAwait(false);
        TaskRecord? task = await createdTask.Content.ReadFromJsonAsync<TaskRecord>().ConfigureAwait(false);
        Assert.IsNotNull(task);
        using HttpResponseMessage restore = await this._client.PostAsync($"/api/tasks/{task.Id:D}/restore", null).ConfigureAwait(false);

        // Assert
        Assert.AreEqual(HttpStatusCode.OK, createdProvider.StatusCode);
        StringAssert.StartsWith(savedProvider.Id, "provider-");
        using JsonDocument updatedJson = JsonDocument.Parse(await updatedProvider.Content.ReadAsStringAsync().ConfigureAwait(false));
        Assert.AreEqual(savedProvider.Id, updatedJson.RootElement.GetProperty("id").GetString());
        Assert.AreEqual(JsonValueKind.Number, updatedJson.RootElement.GetProperty("kind").ValueKind);
        Assert.AreEqual((int)provider.Kind, updatedJson.RootElement.GetProperty("kind").GetInt32());
        Assert.AreEqual(HttpStatusCode.Created, createdFolder.StatusCode);
        Assert.AreEqual($"/api/folders/{folder.Id}", createdFolder.Headers.Location?.OriginalString);
        Assert.AreEqual(HttpStatusCode.Accepted, createdTask.StatusCode);
        Assert.AreEqual($"/api/tasks/{task.Id}", createdTask.Headers.Location?.OriginalString);
        Assert.AreEqual(ExecutionMode.AskBeforeEdit, task.ExecutionMode);
        Assert.AreEqual("peony", task.AgentId);
        Assert.AreEqual(HttpStatusCode.OK, restore.StatusCode);
        Assert.AreEqual("{\"restored\":0}", await restore.Content.ReadAsStringAsync().ConfigureAwait(false));
    }

    [TestMethod]
    public async Task EventStream_ReplaysAfterSequenceAndFlushesLiveEventsAsync()
    {
        // Arrange
        PeonySqliteStore store = new(Path.Combine(this._directory, "peonyai.db"));
        FolderInfo folder = await store.UpsertFolderAsync(this._directory, "Stream").ConfigureAwait(false);
        TaskRecord task = await store.CreateTaskAsync(folder.Id, "Stream", "peony", ExecutionMode.AskBeforeEdit).ConfigureAwait(false);
        TaskEventRecord first = await store.AppendTaskEventAsync(task.Id, "TextDeltaEvent", "{\"delta\":\"first\"}").ConfigureAwait(false);
        TaskEventRecord second = await store.AppendTaskEventAsync(task.Id, "TextDeltaEvent", "{\"delta\":\"second\"}").ConfigureAwait(false);
        using CancellationTokenSource cancellation = new(TimeSpan.FromSeconds(15));
        using HttpRequestMessage request = new(HttpMethod.Get, $"/api/tasks/{task.Id:D}/events?afterSeq={first.Seq.ToString(CultureInfo.InvariantCulture)}");

        // Act
        using HttpResponseMessage streamResponse = await this._client.SendAsync(request, HttpCompletionOption.ResponseHeadersRead, cancellation.Token).ConfigureAwait(false);
        await using Stream stream = await streamResponse.Content.ReadAsStreamAsync(cancellation.Token).ConfigureAwait(false);
        using StreamReader reader = new(stream);
        string? replayId = await reader.ReadLineAsync(cancellation.Token).ConfigureAwait(false);
        string? replayEvent = await reader.ReadLineAsync(cancellation.Token).ConfigureAwait(false);
        string? replayData = await reader.ReadLineAsync(cancellation.Token).ConfigureAwait(false);
        string? separator = await reader.ReadLineAsync(cancellation.Token).ConfigureAwait(false);
        using HttpResponseMessage continuation = await this._client.PostAsJsonAsync($"/api/tasks/{task.Id:D}/messages", new { prompt = "continue" }, cancellation.Token).ConfigureAwait(false);
        string? liveId = await reader.ReadLineAsync(cancellation.Token).ConfigureAwait(false);
        string? liveEvent = await reader.ReadLineAsync(cancellation.Token).ConfigureAwait(false);
        string? liveData = await reader.ReadLineAsync(cancellation.Token).ConfigureAwait(false);

        // Assert
        Assert.AreEqual(HttpStatusCode.OK, streamResponse.StatusCode);
        Assert.AreEqual("text/event-stream", streamResponse.Content.Headers.ContentType?.MediaType);
        Assert.IsTrue(streamResponse.Headers.CacheControl?.NoCache);
        Assert.AreEqual($"id: {second.Seq.ToString(CultureInfo.InvariantCulture)}", replayId);
        Assert.AreEqual("event: TextDeltaEvent", replayEvent);
        Assert.AreEqual("data: {\"delta\":\"second\"}", replayData);
        Assert.AreEqual(string.Empty, separator);
        Assert.AreEqual(HttpStatusCode.Accepted, continuation.StatusCode);
        Assert.IsNotNull(liveId);
        StringAssert.StartsWith(liveId, "id: ");
        Assert.AreEqual("event: RunFailedEvent", liveEvent);
        Assert.IsNotNull(liveData);
        StringAssert.Contains(liveData, "model_provider_missing");
        await cancellation.CancelAsync().ConfigureAwait(false);
    }

    [TestMethod]
    public async Task CompatibilityActions_PreserveAlternateTokensAndBridgeResponsesAsync()
    {
        // Arrange
        using HttpClient compatibilityClient = new() { BaseAddress = this._client.BaseAddress };
        compatibilityClient.DefaultRequestHeaders.Add("x-api-key", this._token);
        const string Messages = "/compat/anthropic/missing/v1/messages";

        // Act
        using HttpResponseMessage missing = await compatibilityClient.PostAsJsonAsync(Messages, new { messages = Array.Empty<object>() }).ConfigureAwait(false);
        using HttpResponseMessage counted = await compatibilityClient.PostAsJsonAsync($"{Messages}/count_tokens", new { messages = Array.Empty<object>() }).ConfigureAwait(false);
        compatibilityClient.DefaultRequestHeaders.Remove("x-api-key");
        compatibilityClient.DefaultRequestHeaders.Authorization = new("Bearer", this._token);
        using HttpResponseMessage bearer = await compatibilityClient.PostAsJsonAsync($"{Messages}/count_tokens", new { messages = Array.Empty<object>() }).ConfigureAwait(false);

        // Assert
        Assert.AreEqual(HttpStatusCode.NotFound, missing.StatusCode);
        using JsonDocument errorJson = JsonDocument.Parse(await missing.Content.ReadAsStringAsync().ConfigureAwait(false));
        Assert.AreEqual("not_found_error", errorJson.RootElement.GetProperty("error").GetProperty("type").GetString());
        Assert.AreEqual(HttpStatusCode.OK, counted.StatusCode);
        using JsonDocument countJson = JsonDocument.Parse(await counted.Content.ReadAsStringAsync().ConfigureAwait(false));
        Assert.AreEqual(JsonValueKind.Number, countJson.RootElement.GetProperty("input_tokens").ValueKind);
        Assert.AreEqual(HttpStatusCode.OK, bearer.StatusCode);
    }
}
