// Copyright (c) ShuaiHua Du. All rights reserved.

using System.Diagnostics;
using System.Globalization;
using System.Net;
using System.Text;
using System.Text.Json;
using System.Text.Json.Serialization;
using System.Threading.Channels;
using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Http;
using Microsoft.Data.Sqlite;
using Microsoft.Extensions.DependencyInjection;
using PeonyAI.Controllers;
using PeonyAI.Persistence.EntityFrameworkCore.Sqlite;
using PeonyAI.Services;

namespace PeonyAI.Tests;

[TestClass]
public sealed class WebApiIntegrationTests
{
    private static readonly JsonSerializerOptions serializerOptions = new(JsonSerializerDefaults.Web)
    {
        Converters = { new JsonStringEnumConverter() },
    };

    private readonly string _token = Guid.NewGuid().ToString("N");
    private string _directory = string.Empty;
    private Process? _host;
    private HttpClient _client = null!;

    [TestInitialize]
    public Task InitializeAsync() => this.StartHostAsync("Production");

    private async Task StartHostAsync(string environment)
    {
        this._directory = Path.Combine(Path.GetTempPath(), $"peonyai-http-{Guid.NewGuid():N}");
        Directory.CreateDirectory(this._directory);
        await EntityFrameworkRepositoryTests.InitializeDatabaseAsync(this._directory).ConfigureAwait(false);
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
        startInfo.Environment["PEONYAI_REPORT_HOST_READY"] = "1";
        startInfo.Environment["PEONYAI_DATA_DIR"] = this._directory;
        startInfo.Environment["PEONYAI_DATABASE_PROVIDER"] = "Sqlite";
        startInfo.Environment["PEONYAI_HOST_TOKEN"] = this._token;
        startInfo.Environment["DOTNET_ENVIRONMENT"] = environment;
        startInfo.Environment["ASPNETCORE_ENVIRONMENT"] = environment;
        TaskCompletionSource<Uri> listening = new(TaskCreationOptions.RunContinuationsAsynchronously);
        this._host = new Process { StartInfo = startInfo, EnableRaisingEvents = true };
        this._host.OutputDataReceived += (_, eventArgs) =>
        {
            const string Marker = "PEONYAI_HOST_READY ";
            string? line = eventArgs.Data;
            if (line?.StartsWith(Marker, StringComparison.Ordinal) == true &&
                Uri.TryCreate(line[Marker.Length..], UriKind.Absolute, out Uri? address) &&
                address.Scheme == "http" && address.Host == "127.0.0.1" && address.Port > 0)
            {
                listening.TrySetResult(address);
            }
        };
        this._host.Exited += (_, _) => listening.TrySetException(new InvalidOperationException("Host exited before listening."));
        Task<string>? hostErrors = null;
        try
        {
            Assert.IsTrue(this._host.Start());
            this._host.BeginOutputReadLine();
            hostErrors = this._host.StandardError.ReadToEndAsync();
            Uri address = await listening.Task.WaitAsync(TimeSpan.FromSeconds(20)).ConfigureAwait(false);
            this._client = new HttpClient { BaseAddress = address, Timeout = TimeSpan.FromSeconds(15) };
            this._client.DefaultRequestHeaders.Add("X-PeonyAI-Token", this._token);
        }
        catch (InvalidOperationException exception) when (hostErrors is not null && this._host.HasExited)
        {
            string diagnostics = await hostErrors.ConfigureAwait(false);
            await this.CleanupAsync().ConfigureAwait(false);
            throw new InvalidOperationException($"Host exited before listening: {diagnostics}", exception);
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
                ForeignKeys = true,
            }.ToString());
            SqliteConnection.ClearPool(poolKey);
            Directory.Delete(this._directory, recursive: true);
        }
    }

    [TestMethod]
    public async Task OpenApi_IsAuthenticatedAndDevelopmentOnlyAsync()
    {
        // Arrange
        const string DocumentPath = "/openapi/legacy.json";

        // Act
        using HttpResponseMessage production = await this._client.GetAsync(DocumentPath).ConfigureAwait(false);
        await this.CleanupAsync().ConfigureAwait(false);
        await this.StartHostAsync("Development").ConfigureAwait(false);
        using HttpClient anonymous = new() { BaseAddress = this._client.BaseAddress };
        using HttpResponseMessage unauthorized = await anonymous.GetAsync(DocumentPath).ConfigureAwait(false);
        using HttpResponseMessage development = await this._client.GetAsync(DocumentPath).ConfigureAwait(false);
        using HttpResponseMessage versioned = await this._client.GetAsync("/openapi/2026-12-20.json").ConfigureAwait(false);

        // Assert
        Assert.AreEqual(HttpStatusCode.NotFound, production.StatusCode);
        Assert.AreEqual(HttpStatusCode.Unauthorized, unauthorized.StatusCode);
        Assert.AreEqual(HttpStatusCode.OK, development.StatusCode);
        using JsonDocument document = JsonDocument.Parse(await development.Content.ReadAsStringAsync().ConfigureAwait(false));
        Assert.IsTrue(document.RootElement.GetProperty("paths").TryGetProperty("/api/tasks", out _));
        Assert.AreEqual(HttpStatusCode.OK, versioned.StatusCode);
        using JsonDocument versionDocument = JsonDocument.Parse(await versioned.Content.ReadAsStringAsync().ConfigureAwait(false));
        JsonElement paths = versionDocument.RootElement.GetProperty("paths");
        JsonElement parameters = paths.GetProperty("/api/tasks").GetProperty("get").GetProperty("parameters");
        Assert.IsTrue(parameters.EnumerateArray().Any(parameter => parameter.GetProperty("name").GetString() == "api-version"
            && parameter.GetProperty("required").GetBoolean()));
        Assert.IsFalse(paths.TryGetProperty("/api/tasks/{id}/events", out _));
    }

    [TestMethod]
    public async Task VersionedErrors_ReplaceOnlyEmptyRestErrorsAsync()
    {
        // Arrange
        this._client.DefaultRequestHeaders.Add("api-version", "2026-12-20");
        this._client.DefaultRequestHeaders.AcceptLanguage.ParseAdd("en-US");
        using StringContent malformedBody = new("{", Encoding.UTF8, "application/json");
        using StringContent unsupportedBody = new("{}", Encoding.UTF8, "text/plain");

        // Act
        using HttpResponseMessage invalid = await this._client.PostAsync("/api/tasks", malformedBody).ConfigureAwait(false);
        using HttpResponseMessage unsupported = await this._client.PostAsync("/api/tasks", unsupportedBody).ConfigureAwait(false);
        using HttpResponseMessage missing = await this._client.GetAsync($"/api/tasks/{Guid.NewGuid():D}").ConfigureAwait(false);
        using HttpResponseMessage blankPrompt = await this._client.PostAsJsonAsync("/api/tasks", new { prompt = " " }).ConfigureAwait(false);
        this._client.DefaultRequestHeaders.Remove("api-version");
        this._client.DefaultRequestHeaders.Add("api-version", "2026-01-01");
        using HttpResponseMessage unknownVersion = await this._client.GetAsync("/api/tasks").ConfigureAwait(false);

        // Assert
        await AssertProblemAsync(invalid, HttpStatusCode.BadRequest, "request.invalid", "Invalid request").ConfigureAwait(false);
        await AssertProblemAsync(unsupported, HttpStatusCode.UnsupportedMediaType, "request.unsupported_media_type", "Unsupported media type").ConfigureAwait(false);
        await AssertProblemAsync(missing, HttpStatusCode.NotFound, "resource.not_found", "Resource not found").ConfigureAwait(false);
        await AssertProblemAsync(blankPrompt, HttpStatusCode.BadRequest, "task.prompt_required", "Missing prompt").ConfigureAwait(false);
        await AssertProblemAsync(unknownVersion, HttpStatusCode.BadRequest, "api.unsupported_version", "Unsupported API version").ConfigureAwait(false);

        static async Task AssertProblemAsync(HttpResponseMessage response, HttpStatusCode status, string code, string title)
        {
            Assert.AreEqual(status, response.StatusCode);
            Assert.AreEqual("application/problem+json", response.Content.Headers.ContentType?.MediaType);
            using JsonDocument document = JsonDocument.Parse(await response.Content.ReadAsStringAsync().ConfigureAwait(false));
            Assert.AreEqual((int)status, document.RootElement.GetProperty("status").GetInt32());
            Assert.AreEqual(code, document.RootElement.GetProperty("code").GetString());
            Assert.AreEqual(title, document.RootElement.GetProperty("title").GetString());
        }
    }

    [TestMethod]
    public async Task Routes_PreserveAuthenticationValidationAndEmptyNotFoundAsync()
    {
        // Arrange
        using HttpClient anonymous = new() { BaseAddress = this._client.BaseAddress };
        string missingTask = $"/api/tasks/{Guid.NewGuid():D}";
        string[] listRoutes = ["/api/models/providers", "/api/profiles", "/api/folders", "/api/tasks", "/api/tools", "/api/skills/paths", "/api/mcp", "/api/schedules", "/api/schedules/runs", "/api/schedules/runs/active"];

        // Act
        using HttpResponseMessage health = await anonymous.GetAsync("/health").ConfigureAwait(false);
        using HttpResponseMessage oldHealth = await this._client.GetAsync("/healthz").ConfigureAwait(false);
        using HttpResponseMessage unauthorized = await anonymous.GetAsync("/api/tasks").ConfigureAwait(false);
        using HttpResponseMessage blankPrompt = await this._client.PostAsJsonAsync("/api/tasks", new { prompt = " " }).ConfigureAwait(false);
        using HttpRequestMessage englishRequest = new(HttpMethod.Post, $"{missingTask}/messages") { Content = JsonContent.Create(new { prompt = " " }) };
        englishRequest.Headers.AcceptLanguage.ParseAdd("en-US");
        using HttpResponseMessage englishPrompt = await this._client.SendAsync(englishRequest).ConfigureAwait(false);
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
        Assert.IsFalse(health.Headers.Contains("Server"));
        Assert.AreEqual(HttpStatusCode.NotFound, oldHealth.StatusCode);
        using JsonDocument healthJson = JsonDocument.Parse(await health.Content.ReadAsStringAsync().ConfigureAwait(false));
        Assert.AreEqual("healthy", healthJson.RootElement.GetProperty("status").GetString());
        Assert.AreEqual(HttpStatusCode.Unauthorized, unauthorized.StatusCode);
        Assert.IsFalse(unauthorized.Headers.Contains("Server"));
        Assert.AreEqual(HttpStatusCode.BadRequest, blankPrompt.StatusCode);
        Assert.AreEqual(HttpStatusCode.BadRequest, englishPrompt.StatusCode);
        Assert.AreEqual("application/problem+json", blankPrompt.Content.Headers.ContentType?.MediaType);
        Assert.AreEqual("application/problem+json", englishPrompt.Content.Headers.ContentType?.MediaType);
        using JsonDocument chineseProblem = JsonDocument.Parse(await blankPrompt.Content.ReadAsStringAsync().ConfigureAwait(false));
        using JsonDocument englishProblem = JsonDocument.Parse(await englishPrompt.Content.ReadAsStringAsync().ConfigureAwait(false));
        Assert.AreEqual(chineseProblem.RootElement.GetProperty("requestId").GetString(), blankPrompt.Headers.GetValues("X-Request-Id").Single());
        Assert.AreEqual(chineseProblem.RootElement.GetProperty("traceId").GetString(), blankPrompt.Headers.GetValues("X-Trace-Id").Single());
        Assert.AreEqual("task.prompt_required", chineseProblem.RootElement.GetProperty("code").GetString());
        Assert.AreEqual("task.prompt_required", englishProblem.RootElement.GetProperty("code").GetString());
        Assert.AreEqual("缺少提示词", chineseProblem.RootElement.GetProperty("title").GetString());
        Assert.AreEqual("请输入提示词。", chineseProblem.RootElement.GetProperty("detail").GetString());
        Assert.AreEqual("Missing prompt", englishProblem.RootElement.GetProperty("title").GetString());
        Assert.AreEqual("Prompt is required.", englishProblem.RootElement.GetProperty("detail").GetString());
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
            Assert.IsFalse(string.IsNullOrWhiteSpace(response.Headers.GetValues("X-Request-Id").Single()), route);
            using JsonDocument body = JsonDocument.Parse(await response.Content.ReadAsStringAsync().ConfigureAwait(false));
            Assert.AreEqual(JsonValueKind.Array, body.RootElement.ValueKind, route);
        }
    }

    [TestMethod]
    [DataRow("fr-FR, en-GB;q=0.9, zh-CN;q=0.4", "en-US", "Workspace folder not found")]
    [DataRow("zh-CN;q=0.2, en;q=0.8", "en-US", "Workspace folder not found")]
    [DataRow("en;q=0, fr-FR", "zh-CN", "未找到工作目录")]
    public async Task BusinessErrors_NegotiateLanguageAndKeepStableCodeAsync(string acceptLanguage, string expectedLanguage, string expectedTitle)
    {
        // Arrange
        using HttpRequestMessage request = new(HttpMethod.Post, "/api/tasks")
        {
            Content = JsonContent.Create(new { folderId = Guid.NewGuid(), prompt = "hello" }),
        };
        request.Headers.AcceptLanguage.ParseAdd(acceptLanguage);

        // Act
        using HttpResponseMessage response = await this._client.SendAsync(request).ConfigureAwait(false);

        // Assert
        Assert.AreEqual(HttpStatusCode.NotFound, response.StatusCode);
        Assert.AreEqual("application/problem+json", response.Content.Headers.ContentType?.MediaType);
        Assert.AreEqual(expectedLanguage, response.Content.Headers.ContentLanguage.Single());
        Assert.Contains("Accept-Language", response.Headers.Vary);
        using JsonDocument body = JsonDocument.Parse(await response.Content.ReadAsStringAsync().ConfigureAwait(false));
        Assert.AreEqual("urn:peonyai:error:folder.not_found", body.RootElement.GetProperty("type").GetString());
        Assert.AreEqual("folder.not_found", body.RootElement.GetProperty("code").GetString());
        Assert.AreEqual(404, body.RootElement.GetProperty("status").GetInt32());
        Assert.AreEqual(expectedTitle, body.RootElement.GetProperty("title").GetString());
    }

    [TestMethod]
    public async Task BusinessErrors_MapDirectoryAndScheduleValidationAsync()
    {
        // Arrange
        string absentDirectory = Path.Combine(this._directory, "missing");
        ScheduleDefinition schedule = new("", "Test", new(ScheduleTriggerKind.Daily, new TimeOnly(9, 0)), "peony-agent", Guid.NewGuid(), "hello", false, null,
            DateTimeOffset.UtcNow, "PeonyAI/Invalid");

        // Act
        using HttpResponseMessage folder = await this._client.PostAsJsonAsync("/api/folders", new { path = absentDirectory }).ConfigureAwait(false);
        using HttpResponseMessage workspace = await this._client.PutAsJsonAsync("/api/settings/workspace", new { path = absentDirectory }).ConfigureAwait(false);
        using HttpResponseMessage invalidSchedule = await this._client.PostAsJsonAsync("/api/schedules", schedule).ConfigureAwait(false);
        ScheduleDefinition invalidInterval = schedule with
        {
            TimeZoneId = "UTC",
            Trigger = new(ScheduleTriggerKind.Interval, StartAt: DateTimeOffset.UnixEpoch, IntervalMinutes: 0),
        };
        using HttpResponseMessage invalidTrigger = await this._client.PostAsJsonAsync("/api/schedules", invalidInterval, serializerOptions).ConfigureAwait(false);

        // Assert
        foreach ((HttpResponseMessage response, string code) in new[]
        {
            (folder, "folder.directory_not_found"),
            (workspace, "folder.directory_not_found"),
            (invalidSchedule, "schedule.unsupported_time_zone"),
            (invalidTrigger, "schedule.invalid_trigger"),
        })
        {
            Assert.AreEqual(HttpStatusCode.BadRequest, response.StatusCode);
            Assert.AreEqual("application/problem+json", response.Content.Headers.ContentType?.MediaType);
            using JsonDocument body = JsonDocument.Parse(await response.Content.ReadAsStringAsync().ConfigureAwait(false));
            Assert.AreEqual(code, body.RootElement.GetProperty("code").GetString());
            Assert.IsFalse(string.IsNullOrWhiteSpace(body.RootElement.GetProperty("detail").GetString()));
        }
    }

    [TestMethod]
    public async Task ScheduleEndpoints_RoundTripOneTimeAndIntervalTriggersAsync()
    {
        // Arrange
        using HttpResponseMessage folderResponse = await this._client.PostAsJsonAsync("/api/folders", new { path = this._directory }).ConfigureAwait(false);
        FolderInfo? folder = await folderResponse.Content.ReadFromJsonAsync<FolderInfo>(serializerOptions).ConfigureAwait(false);
        Assert.IsNotNull(folder);
        ScheduleTrigger once = new(ScheduleTriggerKind.Once, new TimeOnly(8, 20), new DateOnly(2027, 1, 8));
        ScheduleTrigger interval = new(ScheduleTriggerKind.Interval, StartAt: new DateTimeOffset(2026, 12, 21, 9, 0, 0, TimeSpan.FromHours(8)), IntervalMinutes: 120);
        ScheduleDefinition schedule = new("", "Once", once, "peony-agent", folder.Id, "hello", false, null, DateTimeOffset.UtcNow, "Asia/Shanghai");

        // Act
        using HttpResponseMessage onceResponse = await this._client.PostAsJsonAsync("/api/schedules", schedule, serializerOptions).ConfigureAwait(false);
        using HttpResponseMessage intervalResponse = await this._client.PostAsJsonAsync("/api/schedules", schedule with { Name = "Interval", Trigger = interval }, serializerOptions).ConfigureAwait(false);
        ScheduleDefinition[]? saved = await this._client.GetFromJsonAsync<ScheduleDefinition[]>("/api/schedules", serializerOptions).ConfigureAwait(false);

        // Assert
        Assert.AreEqual(HttpStatusCode.OK, onceResponse.StatusCode);
        Assert.AreEqual(HttpStatusCode.OK, intervalResponse.StatusCode);
        Assert.IsNotNull(saved);
        Assert.AreEqual(once, saved.Single(plan => plan.Name == "Once").Trigger);
        Assert.AreEqual(interval, saved.Single(plan => plan.Name == "Interval").Trigger);
    }

    [TestMethod]
    public async Task BusinessErrors_OmitUnexpectedStorageFailureDetailsAsync()
    {
        // Arrange
        using SqliteConnection connection = new(new SqliteConnectionStringBuilder
        {
            DataSource = Path.Combine(this._directory, "peonyai.db"),
            Pooling = false,
        }.ToString());
        await connection.OpenAsync().ConfigureAwait(false);
        using SqliteCommand command = connection.CreateCommand();
        command.CommandText = "DROP TABLE folders";
        await command.ExecuteNonQueryAsync().ConfigureAwait(false);
        using HttpRequestMessage request = new(HttpMethod.Get, "/api/folders");
        request.Headers.AcceptLanguage.ParseAdd("en");

        // Act
        using HttpResponseMessage response = await this._client.SendAsync(request).ConfigureAwait(false);

        // Assert
        Assert.AreEqual(HttpStatusCode.InternalServerError, response.StatusCode);
        Assert.AreEqual("application/problem+json", response.Content.Headers.ContentType?.MediaType);
        Assert.AreEqual("en-US", response.Content.Headers.ContentLanguage.Single());
        string payload = await response.Content.ReadAsStringAsync().ConfigureAwait(false);
        using JsonDocument body = JsonDocument.Parse(payload);
        Assert.AreEqual("common.internal_error", body.RootElement.GetProperty("code").GetString());
        Assert.AreEqual(500, body.RootElement.GetProperty("status").GetInt32());
        Assert.IsFalse(string.IsNullOrWhiteSpace(body.RootElement.GetProperty("requestId").GetString()));
        Assert.IsFalse(string.IsNullOrWhiteSpace(body.RootElement.GetProperty("traceId").GetString()));
        Assert.DoesNotContain("folders", payload);
        Assert.DoesNotContain("SqliteException", payload);
    }

    [TestMethod]
    public async Task Agents_DefaultDefinitionUsesExistingUpdateAndCatalogAsync()
    {
        // Arrange
        using HttpResponseMessage initial = await this._client.GetAsync("/api/agents").ConfigureAwait(false);
        using JsonDocument initialBody = JsonDocument.Parse(await initial.Content.ReadAsStringAsync().ConfigureAwait(false));
        UserDefinedAgent definition = initialBody.RootElement.GetProperty("userDefinedAgents").EnumerateArray()
            .Single(agent => agent.GetProperty("id").GetString() == "peony-agent").Deserialize<UserDefinedAgent>(serializerOptions)!;
        UserDefinedAgent changed = definition with
        {
            Id = "ignored-body-id",
            Name = "Edited Peony",
            Description = "Edited description",
            AccentColor = "#123456",
            Instructions = "Edited instructions",
            ModelProviderId = "configured-provider",
            ModelId = "configured-model",
            SkillIds = ["alpha", "beta"],
        };

        // Act
        using HttpResponseMessage updated = await this._client.PutAsJsonAsync("/api/agents/custom/peony-agent", changed).ConfigureAwait(false);
        UserDefinedAgent? saved = await updated.Content.ReadFromJsonAsync<UserDefinedAgent>(serializerOptions).ConfigureAwait(false);
        using HttpResponseMessage deleted = await this._client.DeleteAsync("/api/agents/custom/peony-agent").ConfigureAwait(false);
        using HttpResponseMessage catalog = await this._client.GetAsync("/api/agents").ConfigureAwait(false);
        using JsonDocument body = JsonDocument.Parse(await catalog.Content.ReadAsStringAsync().ConfigureAwait(false));

        // Assert
        Assert.AreEqual(HttpStatusCode.OK, initial.StatusCode);
        Assert.AreEqual(HttpStatusCode.OK, updated.StatusCode);
        Assert.IsNotNull(saved);
        Assert.AreEqual("peony-agent", saved.Id);
        Assert.AreEqual(changed.Instructions, saved.Instructions);
        Assert.AreEqual(changed.ModelId, saved.ModelId);
        CollectionAssert.AreEqual(changed.SkillIds.ToArray(), saved.SkillIds.ToArray());
        Assert.AreEqual(HttpStatusCode.NotFound, deleted.StatusCode);
        JsonElement definitions = body.RootElement.GetProperty("userDefinedAgents");
        Assert.AreEqual(1, definitions.GetArrayLength());
        Assert.AreEqual(changed.Name, definitions[0].GetProperty("name").GetString());
        JsonElement descriptor = body.RootElement.GetProperty("adapters").EnumerateArray()
            .Select(adapter => adapter.GetProperty("descriptor")).Single(adapter => adapter.GetProperty("id").GetString() == "peony");
        Assert.AreEqual(changed.Name, descriptor.GetProperty("displayName").GetString());
        Assert.AreEqual(changed.Description, descriptor.GetProperty("description").GetString());
        Assert.AreEqual(changed.AccentColor, descriptor.GetProperty("accentColor").GetString());
    }

    [TestMethod]
    public async Task Agents_ExposeOriginWithoutLegacyFieldAliasAsync()
    {
        // Arrange
        const string Route = "/api/agents";

        // Act
        using HttpResponseMessage response = await this._client.GetAsync(Route).ConfigureAwait(false);
        using JsonDocument body = JsonDocument.Parse(await response.Content.ReadAsStringAsync().ConfigureAwait(false));

        // Assert
        Assert.AreEqual(HttpStatusCode.OK, response.StatusCode);
        JsonElement adapters = body.RootElement.GetProperty("adapters");
        Assert.IsGreaterThan(0, adapters.GetArrayLength());
        foreach (JsonElement adapter in adapters.EnumerateArray())
        {
            JsonElement descriptor = adapter.GetProperty("descriptor");
            string? origin = descriptor.GetProperty("origin").GetString();
            Assert.IsTrue(origin is "Builtin" or "External");
            Assert.IsFalse(descriptor.TryGetProperty("kind", out _));
        }
    }

    [TestMethod]
    [DataRow("""{"prompt":"Hello"}""")]
    [DataRow("""{"prompt":"Hello","folderId":null}""")]
    public async Task FolderlessChat_CreateWithoutFolderAcceptsMissingOrNullIdAsync(string body)
    {
        // Arrange
        using StringContent request = new(body, Encoding.UTF8, "application/json");

        // Act
        using HttpResponseMessage response = await this._client.PostAsync("/api/tasks", request).ConfigureAwait(false);
        using HttpResponseMessage missingFolder = await this._client.PostAsJsonAsync("/api/tasks", new { prompt = "Hello", folderId = Guid.NewGuid() }).ConfigureAwait(false);

        // Assert
        Assert.AreEqual(HttpStatusCode.Accepted, response.StatusCode);
        using JsonDocument created = JsonDocument.Parse(await response.Content.ReadAsStringAsync().ConfigureAwait(false));
        Assert.AreEqual(JsonValueKind.Null, created.RootElement.GetProperty("folderId").ValueKind);
        Assert.AreEqual(HttpStatusCode.NotFound, missingFolder.StatusCode);
    }

    [TestMethod]
    [DataRow("""{"prompt":"Hello","agentId":"codex"}""")]
    [DataRow("""{"prompt":"Hello","contextFiles":["report.md"]}""")]
    [DataRow("""{"prompt":"Hello","executionMode":"AutoHandle"}""")]
    public async Task FolderlessChat_RejectsWorkspaceRequestsBeforeCreatingTaskAsync(string body)
    {
        using StringContent request = new(body, Encoding.UTF8, "application/json");
        using HttpResponseMessage response = await this._client.PostAsync("/api/tasks", request).ConfigureAwait(false);

        Assert.AreEqual(HttpStatusCode.BadRequest, response.StatusCode);
        using JsonDocument problem = JsonDocument.Parse(await response.Content.ReadAsStringAsync().ConfigureAwait(false));
        Assert.AreEqual("task.workspace_required", problem.RootElement.GetProperty("code").GetString());
        ServiceCollection services = new();
        services.AddPeonyAISqliteStorage(Path.Combine(this._directory, "peonyai.db"));
        using ServiceProvider provider = services.BuildServiceProvider();
        Assert.IsEmpty(await provider.GetRequiredService<ITaskRepository>().ListTasksAsync().ConfigureAwait(false));
    }

    [TestMethod]
    [DataRow(false)]
    [DataRow(true)]
    public async Task FolderlessChat_StreamsOriginalTextHistoryWithoutToolsAsync(bool customAgent)
    {
        // Arrange
        using CancellationTokenSource deadline = new(TimeSpan.FromSeconds(15));
        Channel<JsonElement> requests = Channel.CreateUnbounded<JsonElement>();
        TaskCompletionSource releaseWorkspaceTurn = new(TaskCreationOptions.RunContinuationsAsynchronously);
        int turn = 0;
        WebApplicationBuilder builder = WebApplication.CreateSlimBuilder();
        builder.WebHost.UseUrls("http://127.0.0.1:0");
        await using WebApplication model = builder.Build();
        model.MapPost("/v1/chat/completions", async (HttpContext context) =>
        {
            using JsonDocument body = await JsonDocument.ParseAsync(context.Request.Body, cancellationToken: context.RequestAborted).ConfigureAwait(false);
            int index = Interlocked.Increment(ref turn);
            await requests.Writer.WriteAsync(body.RootElement.Clone(), context.RequestAborted).ConfigureAwait(false);
            context.Response.ContentType = "text/event-stream";
            await context.Response.WriteAsync($$"""
                data: {"id":"turn-{{index}}","object":"chat.completion.chunk","created":1700000000,"model":"test-model","choices":[{"index":0,"delta":{"role":"assistant","content":"Reply {{index}}"},"finish_reason":null}]}


                """, context.RequestAborted).ConfigureAwait(false);
            await context.Response.Body.FlushAsync(context.RequestAborted).ConfigureAwait(false);
            if (index == 4)
            {
                await Task.Delay(Timeout.InfiniteTimeSpan, context.RequestAborted).ConfigureAwait(false);
            }
            else if (index == 5)
            {
                await releaseWorkspaceTurn.Task.WaitAsync(context.RequestAborted).ConfigureAwait(false);
            }

            await context.Response.WriteAsync("data: [DONE]\n\n", context.RequestAborted).ConfigureAwait(false);
        });
        await model.StartAsync(deadline.Token).ConfigureAwait(false);
        ModelProviderConfig configuration = new("", "Local model", ModelApiFormat.OpenAIChatCompletions, $"{model.Urls.Single()}/v1", "test-model", true, DateTimeOffset.UtcNow)
        {
            AuthenticationMethod = ModelAuthenticationMethod.None,
        };
        using HttpResponseMessage configured = await this._client.PostAsJsonAsync("/api/models/providers", configuration, deadline.Token).ConfigureAwait(false);
        configured.EnsureSuccessStatusCode();

        const string CustomInstructions = "Reply as a custom editorial assistant.";
        string? agentId = null;
        if (customAgent)
        {
            using HttpResponseMessage createdAgent = await this._client.PostAsJsonAsync("/api/agents/custom", new UserDefinedAgent
            {
                Name = "Editorial assistant",
                Instructions = CustomInstructions,
            }, deadline.Token).ConfigureAwait(false);
            createdAgent.EnsureSuccessStatusCode();
            UserDefinedAgent? savedAgent = await createdAgent.Content.ReadFromJsonAsync<UserDefinedAgent>(cancellationToken: deadline.Token).ConfigureAwait(false);
            Assert.IsNotNull(savedAgent);
            agentId = savedAgent.Id;
        }

        using HttpResponseMessage created = await this._client.PostAsJsonAsync("/api/tasks", new { prompt = "First question", agentId }, deadline.Token).ConfigureAwait(false);
        Assert.AreEqual(HttpStatusCode.Accepted, created.StatusCode);
        TaskRecord? task = await created.Content.ReadFromJsonAsync<TaskRecord>(serializerOptions, deadline.Token).ConfigureAwait(false);
        Assert.IsNotNull(task);
        Assert.AreEqual(agentId ?? "peony-agent", task.AgentId);
        string route = $"/api/tasks/{task.Id:D}";
        ServiceCollection services = new();
        services.AddPeonyAISqliteStorage(Path.Combine(this._directory, "peonyai.db"));
        using ServiceProvider provider = services.BuildServiceProvider();
        ITaskRepository tasks = provider.GetRequiredService<ITaskRepository>();
        ITaskEventStore events = provider.GetRequiredService<ITaskEventStore>();
        IFolderRepository folders = provider.GetRequiredService<IFolderRepository>();
        IFileChangeRepository changes = provider.GetRequiredService<IFileChangeRepository>();
        FileGuardService fileGuard = new(changes, Path.Combine(this._directory, "checkpoints"), events);

        // Act
        await AssertRequestAsync("First question").ConfigureAwait(false);
        TaskEventRecord original = await WaitForTerminalAsync(0).ConfigureAwait(false);
        using HttpResponseMessage regenerated = await PostWhenIdleAsync($"{route}/replies/{original.Seq}/regenerate", null).ConfigureAwait(false);
        Assert.AreEqual(HttpStatusCode.Accepted, regenerated.StatusCode);
        await AssertRequestAsync("First question").ConfigureAwait(false);
        TaskEventRecord alternate = await WaitForTerminalAsync(original.Seq).ConfigureAwait(false);
        using HttpResponseMessage feedback = await this._client.PutAsJsonAsync($"{route}/replies/{alternate.Seq}/feedback", new { feedback = "like" }, deadline.Token).ConfigureAwait(false);
        Assert.AreEqual(HttpStatusCode.NoContent, feedback.StatusCode);
        using HttpResponseMessage rejectedAttachment = await this._client.PostAsJsonAsync($"{route}/messages", new { prompt = "File", contextFiles = new[] { "private.txt" } }, deadline.Token).ConfigureAwait(false);
        Assert.AreEqual(HttpStatusCode.BadRequest, rejectedAttachment.StatusCode);
        using HttpResponseMessage restore = await this._client.PostAsync($"{route}/restore", null, deadline.Token).ConfigureAwait(false);
        Assert.AreEqual(HttpStatusCode.BadRequest, restore.StatusCode);

        using HttpResponseMessage continued = await PostWhenIdleAsync($"{route}/messages", "Follow-up").ConfigureAwait(false);
        Assert.AreEqual(HttpStatusCode.Accepted, continued.StatusCode);
        await AssertRequestAsync("First question", "Reply 1", "Follow-up").ConfigureAwait(false);
        TaskEventRecord followUp = await WaitForTerminalAsync(alternate.Seq).ConfigureAwait(false);
        TaskRecord? reopened = await this._client.GetFromJsonAsync<TaskRecord>(route, serializerOptions, deadline.Token).ConfigureAwait(false);
        Assert.IsNotNull(reopened);
        Assert.IsNull(reopened.FolderId);
        Assert.IsNull(reopened.ExternalSessionId);

        using HttpResponseMessage longRun = await PostWhenIdleAsync($"{route}/messages", "Cancel this turn").ConfigureAwait(false);
        Assert.AreEqual(HttpStatusCode.Accepted, longRun.StatusCode);
        await AssertRequestAsync("First question", "Reply 1", "Follow-up", "Reply 3", "Cancel this turn").ConfigureAwait(false);
        using HttpResponseMessage cancelled = await this._client.PostAsync($"{route}/cancel", null, deadline.Token).ConfigureAwait(false);
        Assert.AreEqual(HttpStatusCode.OK, cancelled.StatusCode);
        TaskEventRecord cancelledEvent = await WaitForTerminalAsync(followUp.Seq, "cancelled").ConfigureAwait(false);
        StringAssert.Contains(cancelledEvent.PayloadJson, "cancelled");

        string firstPath = Directory.CreateDirectory(Path.Combine(this._directory, "first")).FullName;
        string secondPath = Directory.CreateDirectory(Path.Combine(this._directory, "second")).FullName;
        FolderInfo first = await folders.UpsertFolderAsync(firstPath, "First", deadline.Token).ConfigureAwait(false);
        FolderInfo second = await folders.UpsertFolderAsync(secondPath, "Second", deadline.Token).ConfigureAwait(false);
        const string FileName = "same.txt";
        await File.WriteAllTextAsync(Path.Combine(firstPath, FileName), "First original", deadline.Token).ConfigureAwait(false);
        await File.WriteAllTextAsync(Path.Combine(secondPath, FileName), "Second original", deadline.Token).ConfigureAwait(false);

        using HttpResponseMessage selected = await this._client.PutAsJsonAsync($"{route}/workspace", new { folderId = first.Id }, deadline.Token).ConfigureAwait(false);
        Assert.AreEqual(HttpStatusCode.OK, selected.StatusCode);
        using HttpResponseMessage firstTurn = await PostWhenIdleAsync($"{route}/messages", "Work in first folder").ConfigureAwait(false);
        Assert.AreEqual(HttpStatusCode.Accepted, firstTurn.StatusCode);
        await AssertWorkspaceRequestAsync(firstPath, "Work in first folder").ConfigureAwait(false);
        using HttpResponseMessage switched = await this._client.PutAsJsonAsync($"{route}/workspace", new { folderId = second.Id }, deadline.Token).ConfigureAwait(false);
        Assert.AreEqual(HttpStatusCode.OK, switched.StatusCode);
        TaskRecord? switchedTask = await this._client.GetFromJsonAsync<TaskRecord>(route, serializerOptions, deadline.Token).ConfigureAwait(false);
        Assert.IsNotNull(switchedTask);
        Assert.AreEqual(second.Id, switchedTask.WorkspaceFolderId);
        Assert.AreEqual("running", switchedTask.Status);
        using HttpResponseMessage stale = await this._client.PostAsJsonAsync($"{route}/messages", new
        {
            prompt = "Must not start",
            contextFiles = new[] { FileName },
            expectedWorkspace = new { folderId = first.Id },
        }, deadline.Token).ConfigureAwait(false);
        Assert.AreEqual(HttpStatusCode.Conflict, stale.StatusCode);
        JsonElement problem = await stale.Content.ReadFromJsonAsync<JsonElement>(cancellationToken: deadline.Token).ConfigureAwait(false);
        Assert.AreEqual("task.workspace_changed", problem.GetProperty("code").GetString());
        using HttpResponseMessage invalid = await this._client.PutAsJsonAsync($"{route}/workspace", new { folderId = Guid.NewGuid() }, deadline.Token).ConfigureAwait(false);
        Assert.AreEqual(HttpStatusCode.NotFound, invalid.StatusCode);
        using HttpResponseMessage omitted = await this._client.PutAsJsonAsync($"{route}/workspace", new { }, deadline.Token).ConfigureAwait(false);
        Assert.AreEqual(HttpStatusCode.BadRequest, omitted.StatusCode);
        FileChangeRecord firstChange = await SaveArtifactAsync(firstPath, "First updated", "first-result").ConfigureAwait(false);
        releaseWorkspaceTurn.SetResult();
        TaskEventRecord firstWorkspaceReply = await WaitForTerminalAsync(cancelledEvent.Seq).ConfigureAwait(false);

        using HttpResponseMessage secondTurn = await PostWhenIdleAsync($"{route}/messages", "Work in second folder").ConfigureAwait(false);
        Assert.AreEqual(HttpStatusCode.Accepted, secondTurn.StatusCode);
        await AssertWorkspaceRequestAsync(secondPath, "Work in second folder").ConfigureAwait(false);
        await WaitForTerminalAsync(firstWorkspaceReply.Seq).ConfigureAwait(false);
        await SaveArtifactAsync(secondPath, "Second updated", "second-result").ConfigureAwait(false);
        using HttpResponseMessage cleared = await this._client.PutAsJsonAsync($"{route}/workspace", new { folderId = (Guid?)null }, deadline.Token).ConfigureAwait(false);
        Assert.AreEqual(HttpStatusCode.OK, cleared.StatusCode);
        using HttpResponseMessage textAgain = await this._client.PostAsJsonAsync($"{route}/messages", new
        {
            prompt = "Back to text",
            expectedWorkspace = new { folderId = (Guid?)null },
        }, deadline.Token).ConfigureAwait(false);
        Assert.AreEqual(HttpStatusCode.Accepted, textAgain.StatusCode);
        await AssertRequestAsync("First question", "Reply 1", "Follow-up", "Reply 3", "Cancel this turn",
            "Work in first folder", "Reply 5", "Work in second folder", "Reply 6", "Back to text").ConfigureAwait(false);

        // Assert
        TaskRecord? clearedTask = await this._client.GetFromJsonAsync<TaskRecord>(route, serializerOptions, deadline.Token).ConfigureAwait(false);
        Assert.IsNotNull(clearedTask);
        Assert.IsNull(clearedTask.WorkspaceFolderId);
        Assert.IsTrue(clearedTask.HasWorkspaceHistory);
        TaskArtifactContent? preview = await this._client.GetFromJsonAsync<TaskArtifactContent>($"{route}/artifacts/first-result?preview=true", cancellationToken: deadline.Token).ConfigureAwait(false);
        Assert.AreEqual("First updated", preview?.Text);
        using HttpResponseMessage restoreFirst = await this._client.PostAsJsonAsync($"{route}/restore", new { changeId = firstChange.Id }, deadline.Token).ConfigureAwait(false);
        Assert.AreEqual(HttpStatusCode.OK, restoreFirst.StatusCode);
        Assert.AreEqual("First original", await File.ReadAllTextAsync(Path.Combine(firstPath, FileName), deadline.Token).ConfigureAwait(false));
        Assert.AreEqual("Second updated", await File.ReadAllTextAsync(Path.Combine(secondPath, FileName), deadline.Token).ConfigureAwait(false));
        using HttpResponseMessage restoreRemaining = await this._client.PostAsync($"{route}/restore", null, deadline.Token).ConfigureAwait(false);
        Assert.AreEqual(HttpStatusCode.OK, restoreRemaining.StatusCode);
        Assert.AreEqual("Second original", await File.ReadAllTextAsync(Path.Combine(secondPath, FileName), deadline.Token).ConfigureAwait(false));

        async Task AssertWorkspaceRequestAsync(string path, string prompt)
        {
            JsonElement request = await requests.Reader.ReadAsync(deadline.Token).ConfigureAwait(false);
            Assert.IsTrue(request.TryGetProperty("tools", out _));
            StringAssert.Contains(request.GetRawText(), path);
            StringAssert.Contains(request.GetRawText(), "First question");
            StringAssert.Contains(request.GetRawText(), prompt);
        }

        async Task<FileChangeRecord> SaveArtifactAsync(string path, string content, string artifactId)
        {
            FileChangeRecord change = await fileGuard.WriteTextFileAsync(task.Id, path, FileName, content, deadline.Token).ConfigureAwait(false);
            AgentRunEvent artifact = new ArtifactProducedEvent(new ArtifactInfo(artifactId, FileName, FileName, ArtifactType.File));
            await events.AppendTaskEventAsync(task.Id, nameof(ArtifactProducedEvent), JsonSerializer.Serialize(artifact, JsonDefaults.Web), deadline.Token).ConfigureAwait(false);
            return change;
        }

        async Task AssertRequestAsync(params string[] expected)
        {
            JsonElement request = await requests.Reader.ReadAsync(deadline.Token).ConfigureAwait(false);
            Assert.IsFalse(request.TryGetProperty("tools", out _));
            Assert.DoesNotContain(this._directory, request.GetRawText());
            if (customAgent)
            {
                Assert.IsTrue(request.GetProperty("messages").EnumerateArray().Any(message =>
                    message.GetProperty("role").GetString() is "system" or "developer" &&
                    message.GetProperty("content").GetString() == CustomInstructions));
            }

            CollectionAssert.AreEqual(expected, request.GetProperty("messages").EnumerateArray()
                .Where(message => message.GetProperty("role").GetString() is "user" or "assistant")
                .Select(message => message.GetProperty("content").GetString()).ToArray());
        }

        async Task<TaskEventRecord> WaitForTerminalAsync(long afterSeq, string status = "completed")
        {
            while (true)
            {
                IReadOnlyList<TaskEventRecord> history = await events.ListTaskEventsAsync(task.Id, afterSeq, deadline.Token).ConfigureAwait(false);
                if (history.FirstOrDefault(item => item.EventType is nameof(RunCompletedEvent) or nameof(RunFailedEvent)) is { } terminal)
                {
                    Assert.AreEqual(status == "completed" ? nameof(RunCompletedEvent) : nameof(RunFailedEvent), terminal.EventType, terminal.PayloadJson);
                    if ((await tasks.GetTaskAsync(task.Id, deadline.Token).ConfigureAwait(false))?.Status == status)
                    {
                        return terminal;
                    }
                }

                await Task.Delay(TimeSpan.FromMilliseconds(20), deadline.Token).ConfigureAwait(false);
            }
        }

        async Task<HttpResponseMessage> PostWhenIdleAsync(string path, string? prompt)
        {
            while (true)
            {
                HttpResponseMessage response = prompt is null
                    ? await this._client.PostAsync(path, null, deadline.Token).ConfigureAwait(false)
                    : await this._client.PostAsJsonAsync(path, new { prompt }, deadline.Token).ConfigureAwait(false);
                if (response.StatusCode != HttpStatusCode.Conflict)
                {
                    return response;
                }

                response.Dispose();
                await Task.Delay(TimeSpan.FromMilliseconds(20), deadline.Token).ConfigureAwait(false);
            }
        }
    }

    [TestMethod]
    public async Task Actions_PreserveRouteIdsEnumsLocationsAndOptionalBodiesAsync()
    {
        // Arrange
        ModelProviderConfig provider = new("", "Test", ModelApiFormat.OpenAIChatCompletions, "http://127.0.0.1:1", "test", false, DateTimeOffset.UtcNow);

        // Act
        using HttpResponseMessage createdProvider = await this._client.PostAsJsonAsync("/api/models/providers", provider).ConfigureAwait(false);
        ModelProviderConfig? savedProvider = await createdProvider.Content.ReadFromJsonAsync<ModelProviderConfig>(serializerOptions).ConfigureAwait(false);
        Assert.IsNotNull(savedProvider);
        using HttpResponseMessage updatedProvider = await this._client.PutAsJsonAsync($"/api/models/providers/{savedProvider.Id}", provider with { Id = "ignored-body-id" }).ConfigureAwait(false);
        using HttpResponseMessage createdFolder = await this._client.PostAsJsonAsync("/api/folders", new { path = this._directory, name = "Test" }).ConfigureAwait(false);
        FolderInfo? folder = await createdFolder.Content.ReadFromJsonAsync<FolderInfo>().ConfigureAwait(false);
        Assert.IsNotNull(folder);
        using HttpResponseMessage createdTask = await this._client.PostAsJsonAsync("/api/tasks", new { folderId = folder.Id, prompt = "test" }).ConfigureAwait(false);
        TaskRecord? task = await createdTask.Content.ReadFromJsonAsync<TaskRecord>(serializerOptions).ConfigureAwait(false);
        Assert.IsNotNull(task);
        using HttpResponseMessage restore = await this._client.PostAsync($"/api/tasks/{task.Id:D}/restore", null).ConfigureAwait(false);

        // Assert
        Assert.AreEqual(HttpStatusCode.OK, createdProvider.StatusCode);
        StringAssert.StartsWith(savedProvider.Id, "provider-");
        using JsonDocument updatedJson = JsonDocument.Parse(await updatedProvider.Content.ReadAsStringAsync().ConfigureAwait(false));
        Assert.AreEqual(savedProvider.Id, updatedJson.RootElement.GetProperty("id").GetString());
        Assert.AreEqual(JsonValueKind.String, updatedJson.RootElement.GetProperty("apiFormat").ValueKind);
        Assert.AreEqual(provider.ApiFormat.ToString(), updatedJson.RootElement.GetProperty("apiFormat").GetString());
        Assert.AreEqual(HttpStatusCode.Created, createdFolder.StatusCode);
        Assert.AreEqual($"/api/folders/{folder.Id}", createdFolder.Headers.Location?.OriginalString);
        Assert.AreEqual(HttpStatusCode.Accepted, createdTask.StatusCode);
        Assert.AreEqual($"/api/tasks/{task.Id}", createdTask.Headers.Location?.OriginalString);
        Assert.AreEqual(AgentExecutionMode.AskBeforeEdit, task.ExecutionMode);
        Assert.AreEqual("peony-agent", task.AgentId);
        Assert.AreEqual(HttpStatusCode.OK, restore.StatusCode);
        Assert.AreEqual("{\"restored\":0}", await restore.Content.ReadAsStringAsync().ConfigureAwait(false));
    }

    [TestMethod]
    public async Task AzureModels_ValidateConfigurationAndKeepSecretsOutOfResponsesAsync()
    {
        // Arrange
        ModelProviderConfig provider = new("", "Azure", ModelApiFormat.OpenAIResponses,
            "https://resource.openai.azure.com", "deployment", false, DateTimeOffset.UtcNow)
        {
            EndpointType = ModelEndpointType.Azure,
        };

        // Act
        using HttpResponseMessage created = await this._client.PostAsJsonAsync("/api/models/providers", provider).ConfigureAwait(false);
        ModelProviderConfig? saved = await created.Content.ReadFromJsonAsync<ModelProviderConfig>(serializerOptions).ConfigureAwait(false);
        Assert.IsNotNull(saved);
        string path = $"/api/models/providers/{saved.Id}";
        using HttpResponseMessage secret = await this._client.PutAsJsonAsync($"{path}/secret", new { secret = "http-test-secret" }).ConfigureAwait(false);
        using HttpResponseMessage invalid = await this._client.PutAsJsonAsync(path,
            saved with { AuthenticationMethod = (ModelAuthenticationMethod)3 }).ConfigureAwait(false);
        using HttpResponseMessage listed = await this._client.GetAsync("/api/models/providers").ConfigureAwait(false);
        string listJson = await listed.Content.ReadAsStringAsync().ConfigureAwait(false);
        ModelProviderConfig clientSecret = saved with
        {
            AuthenticationMethod = ModelAuthenticationMethod.ClientSecret,
            TenantId = "11111111-1111-1111-1111-111111111111",
            ClientId = "22222222-2222-2222-2222-222222222222",
        };
        using HttpResponseMessage updated = await this._client.PutAsJsonAsync(path, clientSecret).ConfigureAwait(false);
        ModelProviderConfig? reloaded = await updated.Content.ReadFromJsonAsync<ModelProviderConfig>(serializerOptions).ConfigureAwait(false);
        using HttpResponseMessage missingSecret = await this._client.PostAsync($"{path}/test", null).ConfigureAwait(false);
        using JsonDocument connection = JsonDocument.Parse(await missingSecret.Content.ReadAsStringAsync().ConfigureAwait(false));
        using HttpResponseMessage cli = await this._client.PutAsJsonAsync(path,
            saved with { AuthenticationMethod = ModelAuthenticationMethod.AzureCli }).ConfigureAwait(false);

        // Assert
        Assert.AreEqual(HttpStatusCode.OK, created.StatusCode);
        Assert.AreEqual(HttpStatusCode.OK, secret.StatusCode);
        using JsonDocument secretJson = JsonDocument.Parse(await secret.Content.ReadAsStringAsync().ConfigureAwait(false));
        Assert.IsTrue(secretJson.RootElement.GetProperty("hasSecret").GetBoolean());
        Assert.AreEqual(saved.Id, secretJson.RootElement.GetProperty("providerId").GetString());
        Assert.IsFalse(secretJson.RootElement.TryGetProperty("secret", out _));
        Assert.AreEqual(HttpStatusCode.BadRequest, invalid.StatusCode);
        Assert.AreEqual("application/problem+json", invalid.Content.Headers.ContentType?.MediaType);
        using JsonDocument invalidProblem = JsonDocument.Parse(await invalid.Content.ReadAsStringAsync().ConfigureAwait(false));
        Assert.AreEqual("model.unsupported_provider", invalidProblem.RootElement.GetProperty("code").GetString());
        Assert.IsFalse(listJson.Contains("http-test-secret", StringComparison.Ordinal));
        Assert.IsFalse(listJson.Contains("\"secret\"", StringComparison.Ordinal));
        using JsonDocument metadata = JsonDocument.Parse(listJson);
        Assert.AreEqual(ModelAuthenticationMethod.ApiKey.ToString(), metadata.RootElement[0].GetProperty("authenticationMethod").GetString());
        Assert.IsNotNull(reloaded);
        Assert.AreEqual(clientSecret.AuthenticationMethod, reloaded.AuthenticationMethod);
        Assert.AreEqual(clientSecret.TenantId, reloaded.TenantId);
        Assert.AreEqual(clientSecret.ClientId, reloaded.ClientId);
        Assert.AreEqual(HttpStatusCode.OK, missingSecret.StatusCode);
        Assert.IsFalse(connection.RootElement.GetProperty("success").GetBoolean());
        Assert.AreEqual("model.connection_settings_missing", connection.RootElement.GetProperty("errorCode").GetString());
        StringAssert.Contains(connection.RootElement.GetProperty("message").GetString()!, "required");
        Assert.AreEqual(HttpStatusCode.OK, cli.StatusCode);
    }

    [TestMethod]
    [DataRow(ModelApiFormat.OpenAIChatCompletions, ModelEndpointType.OpenAI, ModelAuthenticationMethod.ApiKey)]
    [DataRow(ModelApiFormat.OpenAIResponses, ModelEndpointType.OpenAI, ModelAuthenticationMethod.ApiKey)]
    [DataRow(ModelApiFormat.AnthropicMessages, ModelEndpointType.Anthropic, ModelAuthenticationMethod.ApiKey)]
    [DataRow(ModelApiFormat.GeminiGenerateContent, ModelEndpointType.Google, ModelAuthenticationMethod.ApiKey)]
    [DataRow(ModelApiFormat.OpenAIChatCompletions, ModelEndpointType.Custom, ModelAuthenticationMethod.None)]
    [DataRow(ModelApiFormat.OpenAIResponses, ModelEndpointType.Azure, ModelAuthenticationMethod.AzureCli)]
    [DataRow(ModelApiFormat.AnthropicMessages, ModelEndpointType.Azure, ModelAuthenticationMethod.ClientSecret)]
    [DataRow(ModelApiFormat.OpenAIResponses, ModelEndpointType.Azure, ModelAuthenticationMethod.DefaultAzureCredential)]
    public async Task ModelProviders_AcceptStringEnumsWithSemanticJsonFieldNamesAsync(ModelApiFormat providerType, ModelEndpointType endpointType, ModelAuthenticationMethod authenticationMethod)
    {
        // Arrange
        bool usesClientSecret = authenticationMethod == ModelAuthenticationMethod.ClientSecret;
        bool usesAzureCli = authenticationMethod == ModelAuthenticationMethod.AzureCli;
        object payload = new
        {
            id = string.Empty,
            name = "String enums",
            apiFormat = providerType.ToString(),
            endpointType = endpointType.ToString(),
            authenticationMethod = authenticationMethod.ToString(),
            baseUrl = "https://resource.openai.azure.com",
            defaultModel = "deployment",
            enabled = false,
            updatedAt = DateTimeOffset.UtcNow,
            tenantId = usesClientSecret || usesAzureCli ? "11111111-1111-1111-1111-111111111111" : null,
            subscriptionId = usesAzureCli ? "33333333-3333-3333-3333-333333333333" : null,
            clientId = usesClientSecret ? "22222222-2222-2222-2222-222222222222" : null,
        };

        // Act
        using HttpResponseMessage created = await this._client.PostAsJsonAsync("/api/models/providers", payload).ConfigureAwait(false);
        Assert.AreEqual(HttpStatusCode.OK, created.StatusCode);
        ModelProviderConfig? saved = await created.Content.ReadFromJsonAsync<ModelProviderConfig>(serializerOptions).ConfigureAwait(false);
        Assert.IsNotNull(saved);
        using HttpResponseMessage updated = await this._client.PutAsJsonAsync($"/api/models/providers/{saved.Id}", payload).ConfigureAwait(false);
        using HttpResponseMessage listed = await this._client.GetAsync("/api/models/providers").ConfigureAwait(false);

        // Assert
        Assert.AreEqual(providerType, saved.ApiFormat);
        Assert.AreEqual(endpointType, saved.EndpointType);
        Assert.AreEqual(authenticationMethod, saved.AuthenticationMethod);
        Assert.AreEqual(usesAzureCli ? "33333333-3333-3333-3333-333333333333" : null, saved.SubscriptionId);
        Assert.AreEqual(HttpStatusCode.OK, updated.StatusCode);
        using JsonDocument response = JsonDocument.Parse(await updated.Content.ReadAsStringAsync().ConfigureAwait(false));
        Assert.AreEqual(providerType.ToString(), response.RootElement.GetProperty("apiFormat").GetString());
        Assert.AreEqual(endpointType.ToString(), response.RootElement.GetProperty("endpointType").GetString());
        Assert.AreEqual(authenticationMethod.ToString(), response.RootElement.GetProperty("authenticationMethod").GetString());
        Assert.IsFalse(response.RootElement.TryGetProperty("kind", out _));
        Assert.IsFalse(response.RootElement.TryGetProperty("authenticationKind", out _));
        using JsonDocument providers = JsonDocument.Parse(await listed.Content.ReadAsStringAsync().ConfigureAwait(false));
        Assert.AreEqual(providerType.ToString(), providers.RootElement[0].GetProperty("apiFormat").GetString());
        Assert.AreEqual(authenticationMethod.ToString(), providers.RootElement[0].GetProperty("authenticationMethod").GetString());
        Assert.AreEqual(saved.SubscriptionId, providers.RootElement[0].GetProperty("subscriptionId").GetString());
    }

    [TestMethod]
    public async Task CustomAgent_CreateAndUpdateRejectBlankNamesWithoutChangingStoredAgentAsync()
    {
        // Arrange
        UserDefinedAgent valid = new() { Name = "Custom agent" };
        UserDefinedAgent invalid = valid with { Name = " " };
        const string AgentsPath = "/api/agents/custom";
        using HttpResponseMessage created = await this._client.PostAsJsonAsync(AgentsPath, valid).ConfigureAwait(false);
        created.EnsureSuccessStatusCode();
        UserDefinedAgent? saved = await created.Content.ReadFromJsonAsync<UserDefinedAgent>().ConfigureAwait(false);
        Assert.IsNotNull(saved);

        // Act
        using HttpResponseMessage invalidCreate = await this._client.PostAsJsonAsync(AgentsPath, invalid).ConfigureAwait(false);
        using HttpResponseMessage invalidUpdate = await this._client.PutAsJsonAsync($"{AgentsPath}/{saved.Id}", invalid).ConfigureAwait(false);
        ServiceCollection services = new();
        services.AddPeonyAISqliteStorage(Path.Combine(this._directory, "peonyai.db"));
        using ServiceProvider provider = services.BuildServiceProvider();
        IReadOnlyList<UserDefinedAgent> agents = await provider.GetRequiredService<IUserDefinedAgentRepository>().ListUserDefinedAgentsAsync().ConfigureAwait(false);

        // Assert
        Assert.HasCount(1, agents.Where(agent => agent.Id.StartsWith("custom-", StringComparison.Ordinal)));
        Assert.AreEqual(valid.Name, agents.Single(agent => agent.Id == saved.Id).Name);
        foreach (HttpResponseMessage response in new[] { invalidCreate, invalidUpdate })
        {
            Assert.AreEqual(HttpStatusCode.BadRequest, response.StatusCode);
            Assert.AreEqual("application/problem+json", response.Content.Headers.ContentType?.MediaType);
            using JsonDocument problem = JsonDocument.Parse(await response.Content.ReadAsStringAsync().ConfigureAwait(false));
            Assert.AreEqual("agent.name_required", problem.RootElement.GetProperty("code").GetString());
        }
    }

    [TestMethod]
    public async Task TaskPage_IsBoundedAndDeterministicWithoutChangingLegacyListAsync()
    {
        // Arrange
        string databasePath = Path.Combine(this._directory, "peonyai.db");
        ServiceCollection services = new();
        services.AddPeonyAISqliteStorage(databasePath);
        using ServiceProvider provider = services.BuildServiceProvider();
        FolderInfo folder = await provider.GetRequiredService<IFolderRepository>().UpsertFolderAsync(this._directory, "Page").ConfigureAwait(false);
        ITaskRepository repository = provider.GetRequiredService<ITaskRepository>();
        TaskRecord firstTask = await repository.CreateTaskAsync(folder.Id, "First task", "peony", AgentExecutionMode.PlanOnly, "queued").ConfigureAwait(false);
        TaskRecord secondTask = await repository.CreateTaskAsync(folder.Id, "Second task", "peony", AgentExecutionMode.PlanOnly, "queued").ConfigureAwait(false);
        using (SqliteConnection connection = new(new SqliteConnectionStringBuilder { DataSource = databasePath }.ConnectionString))
        {
            await connection.OpenAsync().ConfigureAwait(false);
            using SqliteCommand command = connection.CreateCommand();
            command.CommandText = "UPDATE tasks SET updated_at = (SELECT MAX(updated_at) FROM tasks)";
            await command.ExecuteNonQueryAsync().ConfigureAwait(false);
        }

        // Act
        PagedResult<TaskRecord>? first = await this._client.GetFromJsonAsync<PagedResult<TaskRecord>>("/api/tasks/page?pageSize=1", serializerOptions).ConfigureAwait(false);
        PagedResult<TaskRecord>? second = await this._client.GetFromJsonAsync<PagedResult<TaskRecord>>("/api/tasks/page?pageNumber=2&pageSize=1", serializerOptions).ConfigureAwait(false);
        PagedResult<TaskRecord>? beyond = await this._client.GetFromJsonAsync<PagedResult<TaskRecord>>("/api/tasks/page?pageNumber=2147483647", serializerOptions).ConfigureAwait(false);
        TaskRecord[]? legacy = await this._client.GetFromJsonAsync<TaskRecord[]>("/api/tasks", serializerOptions).ConfigureAwait(false);
        using HttpResponseMessage invalid = await this._client.GetAsync("/api/tasks/page?pageSize=101").ConfigureAwait(false);

        // Assert
        Assert.IsNotNull(first);
        Assert.IsNotNull(second);
        Assert.IsNotNull(beyond);
        Assert.IsNotNull(legacy);
        Assert.AreEqual(HttpStatusCode.BadRequest, invalid.StatusCode);
        Assert.AreEqual(2, first.TotalCount);
        Assert.IsTrue(first.HasNextPage);
        Assert.IsFalse(second.HasNextPage);
        CollectionAssert.AreEqual(new[] { firstTask.Id, secondTask.Id }.OrderDescending().ToArray(), new[] { first.Items.Single().Id, second.Items.Single().Id });
        Assert.HasCount(0, beyond.Items);
        Assert.HasCount(2, legacy);
    }

    [TestMethod]
    public async Task TaskManagement_RenamesPinsAndDeletesOnlyConversationRecordsAsync()
    {
        // Arrange
        ServiceCollection services = new();
        services.AddPeonyAISqliteStorage(Path.Combine(this._directory, "peonyai.db"));
        await using ServiceProvider provider = services.BuildServiceProvider();
        FolderInfo folder = await provider.GetRequiredService<IFolderRepository>().UpsertFolderAsync(this._directory, "Workspace").ConfigureAwait(false);
        ITaskRepository tasks = provider.GetRequiredService<ITaskRepository>();
        ITaskEventStore events = provider.GetRequiredService<ITaskEventStore>();
        IFileChangeRepository changes = provider.GetRequiredService<IFileChangeRepository>();
        IScheduleRepository schedules = provider.GetRequiredService<IScheduleRepository>();
        TaskRecord target = await tasks.CreateTaskAsync(folder.Id, "Old name", "peony-agent", AgentExecutionMode.PlanOnly, "completed").ConfigureAwait(false);
        TaskRecord running = await tasks.CreateTaskAsync(folder.Id, "Active", "peony-agent", AgentExecutionMode.PlanOnly, "running").ConfigureAwait(false);
        string outputPath = Path.Combine(this._directory, "report.md");
        await File.WriteAllTextAsync(outputPath, "unchanged").ConfigureAwait(false);
        DateTimeOffset now = DateTimeOffset.UtcNow;
        await events.AppendTaskEventAsync(target.Id, "UserMessageEvent", "{}").ConfigureAwait(false);
        await changes.RecordFileChangeAsync(new(Guid.CreateVersion7(), target.Id, "report.md", FileChangeType.Modified, null, "diff", false, now)).ConfigureAwait(false);
        ScheduleDefinition schedule = new("management-schedule", "Review", new(ScheduleTriggerKind.Weekly, new TimeOnly(12, 0), Weekdays: [DayOfWeek.Monday]),
            "peony-agent", folder.Id, "Prompt", false, null, now);
        await schedules.UpsertScheduleAsync(schedule).ConfigureAwait(false);
        ScheduleRunRecord history = await schedules.RecordScheduleRunAsync(new("management-run", schedule.Id, "success", "Summary", now, target.Id), "Summary", now).ConfigureAwait(false);
        string url = $"/api/tasks/{target.Id:D}";

        // Act
        using HttpResponseMessage invalidTitle = await this._client.PutAsJsonAsync($"{url}/title", new { title = "  " }).ConfigureAwait(false);
        using HttpResponseMessage renamed = await this._client.PutAsJsonAsync($"{url}/title", new { title = "  New name  " }).ConfigureAwait(false);
        using HttpResponseMessage invalidPin = await this._client.PutAsJsonAsync($"{url}/pin", new { }).ConfigureAwait(false);
        using HttpResponseMessage pinned = await this._client.PutAsJsonAsync($"{url}/pin", new { pinned = true }).ConfigureAwait(false);
        TaskRecord? updated = await this._client.GetFromJsonAsync<TaskRecord>(url, serializerOptions).ConfigureAwait(false);
        PagedResult<TaskRecord>? page = await this._client.GetFromJsonAsync<PagedResult<TaskRecord>>("/api/tasks/page?pageSize=1", serializerOptions).ConfigureAwait(false);
        using CancellationTokenSource deadline = new(TimeSpan.FromSeconds(10));
        using HttpResponseMessage stream = await this._client.GetAsync($"{url}/events", HttpCompletionOption.ResponseHeadersRead, deadline.Token).ConfigureAwait(false);
        using StreamReader reader = new(await stream.Content.ReadAsStreamAsync(deadline.Token).ConfigureAwait(false));
        using HttpResponseMessage activeConflict = await this._client.DeleteAsync($"/api/tasks/{running.Id:D}").ConfigureAwait(false);
        using HttpResponseMessage deleted = await this._client.DeleteAsync(url).ConfigureAwait(false);
        string remainingEvents = await reader.ReadToEndAsync(deadline.Token).ConfigureAwait(false);
        using HttpResponseMessage missing = await this._client.GetAsync(url).ConfigureAwait(false);
        using HttpResponseMessage missingDelete = await this._client.DeleteAsync(url).ConfigureAwait(false);

        // Assert
        Assert.AreEqual(HttpStatusCode.BadRequest, invalidTitle.StatusCode);
        Assert.AreEqual(HttpStatusCode.NoContent, renamed.StatusCode);
        Assert.AreEqual(HttpStatusCode.BadRequest, invalidPin.StatusCode);
        Assert.AreEqual(HttpStatusCode.NoContent, pinned.StatusCode);
        Assert.IsNotNull(updated);
        Assert.AreEqual("New name", updated.Title);
        Assert.AreEqual(target.UpdatedAt, updated.UpdatedAt);
        Assert.IsNotNull(updated.PinOrder);
        Assert.AreEqual(target.Id, page?.Items.Single().Id);
        Assert.AreEqual(HttpStatusCode.Conflict, activeConflict.StatusCode);
        Assert.AreEqual(HttpStatusCode.NoContent, deleted.StatusCode);
        StringAssert.Contains(remainingEvents, "event: UserMessageEvent");
        Assert.AreEqual(HttpStatusCode.NotFound, missing.StatusCode);
        Assert.AreEqual(HttpStatusCode.NotFound, missingDelete.StatusCode);
        Assert.HasCount(0, await events.ListTaskEventsAsync(target.Id).ConfigureAwait(false));
        Assert.HasCount(0, await changes.ListFileChangesAsync(target.Id).ConfigureAwait(false));
        Assert.AreEqual(running, await tasks.GetTaskAsync(running.Id).ConfigureAwait(false));
        Assert.AreEqual(history, (await schedules.ListScheduleRunsAsync(10).ConfigureAwait(false)).Single());
        Assert.AreEqual("unchanged", await File.ReadAllTextAsync(outputPath).ConfigureAwait(false));
    }

    [TestMethod]
    public async Task TaskArtifacts_ReadsOnlyTheRequestedTaskHistoryAsync()
    {
        // Arrange
        ServiceCollection services = new();
        services.AddPeonyAISqliteStorage(Path.Combine(this._directory, "peonyai.db"));
        using ServiceProvider provider = services.BuildServiceProvider();
        FolderInfo folder = await provider.GetRequiredService<IFolderRepository>().UpsertFolderAsync(this._directory, "Artifacts").ConfigureAwait(false);
        ITaskRepository tasks = provider.GetRequiredService<ITaskRepository>();
        TaskRecord task = await tasks.CreateTaskAsync(folder.Id, "With output", "peony", AgentExecutionMode.PlanOnly, "completed").ConfigureAwait(false);
        TaskRecord empty = await tasks.CreateTaskAsync(folder.Id, "Without output", "peony", AgentExecutionMode.PlanOnly, "completed").ConfigureAwait(false);
        ITaskEventStore events = provider.GetRequiredService<ITaskEventStore>();
        await File.WriteAllTextAsync(Path.Combine(this._directory, "report.md"), "# Report").ConfigureAwait(false);
        await File.WriteAllTextAsync(Path.Combine(this._directory, "table.csv"), "Name,Value\n\"One, two\",3").ConfigureAwait(false);
        string largePath = Path.Combine(this._directory, "large.txt");
        await File.WriteAllTextAsync(largePath, new string('x', (128 * 1024) + 1)).ConfigureAwait(false);
        List<ArtifactInfo> recorded = [
            new("result", "Report", "report.md", ArtifactType.Markdown),
            new("table", "Table", "table.csv", ArtifactType.Table),
            new("outside", "Outside", "../outside.txt", ArtifactType.File),
            new("missing", "Missing", "missing.txt", ArtifactType.File),
            new("large", "Large", "large.txt", ArtifactType.File),
        ];
        if (!OperatingSystem.IsWindows())
        {
            File.CreateSymbolicLink(Path.Combine(this._directory, "linked.md"), Path.Combine(this._directory, "report.md"));
            recorded.Add(new("linked", "Symbolic link", "linked.md", ArtifactType.Markdown));
        }

        foreach (ArtifactInfo artifact in recorded)
        {
            AgentRunEvent artifactEvent = new ArtifactProducedEvent(artifact);
            await events.AppendTaskEventAsync(task.Id, nameof(ArtifactProducedEvent), JsonSerializer.Serialize(artifactEvent, JsonDefaults.Web)).ConfigureAwait(false);
        }
        await events.AppendTaskEventAsync(task.Id, nameof(TextDeltaEvent), """{"delta":"done"}""").ConfigureAwait(false);

        // Act
        ArtifactInfo[]? artifacts = await this._client.GetFromJsonAsync<ArtifactInfo[]>($"/api/tasks/{task.Id:D}/artifacts", serializerOptions).ConfigureAwait(false);
        ArtifactInfo[]? emptyArtifacts = await this._client.GetFromJsonAsync<ArtifactInfo[]>($"/api/tasks/{empty.Id:D}/artifacts", serializerOptions).ConfigureAwait(false);
        using HttpResponseMessage missing = await this._client.GetAsync($"/api/tasks/{Guid.NewGuid():D}/artifacts").ConfigureAwait(false);
        string route = $"/api/tasks/{task.Id:D}/artifacts";
        TaskArtifactContent? preview = await this._client.GetFromJsonAsync<TaskArtifactContent>($"{route}/result?preview=true", serializerOptions).ConfigureAwait(false);
        TaskArtifactContent? table = await this._client.GetFromJsonAsync<TaskArtifactContent>($"{route}/table?preview=true", serializerOptions).ConfigureAwait(false);
        TaskArtifactContent? large = await this._client.GetFromJsonAsync<TaskArtifactContent>($"{route}/large?preview=true", serializerOptions).ConfigureAwait(false);
        using HttpResponseMessage outside = await this._client.GetAsync($"{route}/outside?preview=true").ConfigureAwait(false);
        using HttpResponseMessage missingFile = await this._client.GetAsync($"{route}/missing").ConfigureAwait(false);
        using HttpResponseMessage linked = await this._client.GetAsync($"{route}/linked").ConfigureAwait(false);

        // Assert
        Assert.IsNotNull(artifacts);
        CollectionAssert.AreEqual(recorded.ToArray(), artifacts);
        Assert.IsNotNull(emptyArtifacts);
        Assert.HasCount(0, emptyArtifacts);
        Assert.AreEqual(HttpStatusCode.NotFound, missing.StatusCode);
        Assert.AreEqual("# Report", preview?.Text);
        CollectionAssert.AreEqual(new[] { "One, two", "3" }, table?.Rows?[1]);
        Assert.AreEqual(HttpStatusCode.NotFound, outside.StatusCode);
        Assert.AreEqual(HttpStatusCode.NotFound, missingFile.StatusCode);
        Assert.AreEqual(HttpStatusCode.NotFound, linked.StatusCode);
        Assert.AreEqual(largePath, large?.Path);
        Assert.IsNull(large?.Text);
        Assert.IsNull(large?.Rows);
    }

    [TestMethod]
    public async Task TaskReply_RegenerationFailurePreservesTheOriginalQuestionAndReplyAsync()
    {
        // Arrange
        ServiceCollection services = new();
        services.AddPeonyAISqliteStorage(Path.Combine(this._directory, "peonyai.db"));
        using ServiceProvider provider = services.BuildServiceProvider();
        FolderInfo folder = await provider.GetRequiredService<IFolderRepository>().UpsertFolderAsync(this._directory, "Replies").ConfigureAwait(false);
        TaskRecord task = await provider.GetRequiredService<ITaskRepository>()
            .CreateTaskAsync(folder.Id, "Replies", "peony", AgentExecutionMode.AutoHandle, "completed").ConfigureAwait(false);
        ITaskEventStore events = provider.GetRequiredService<ITaskEventStore>();
        TaskEventRecord question = await events.AppendTaskEventAsync(task.Id, "UserMessageEvent", """{"content":"Original question"}""").ConfigureAwait(false);
        await events.AppendTaskEventAsync(task.Id, nameof(TextDeltaEvent), """{"delta":"Original reply"}""").ConfigureAwait(false);
        TaskEventRecord reply = await events.AppendTaskEventAsync(task.Id, nameof(RunCompletedEvent), """{"summary":"Completed"}""").ConfigureAwait(false);
        using CancellationTokenSource cancellation = new(TimeSpan.FromSeconds(15));

        // Act
        using HttpResponseMessage response = await this._client.PostAsync($"/api/tasks/{task.Id:D}/replies/{reply.Seq}/regenerate", null, cancellation.Token).ConfigureAwait(false);

        // Assert
        Assert.AreEqual(HttpStatusCode.Accepted, response.StatusCode);
        IReadOnlyList<TaskEventRecord> history;
        do
        {
            history = await events.ListTaskEventsAsync(task.Id, cancellationToken: cancellation.Token).ConfigureAwait(false);
            if (history[^1].EventType != nameof(RunFailedEvent))
            {
                await Task.Delay(TimeSpan.FromMilliseconds(20), cancellation.Token).ConfigureAwait(false);
            }
        }
        while (history[^1].EventType != nameof(RunFailedEvent));

        Assert.HasCount(1, history.Where(item => item.EventType == "UserMessageEvent"));
        StringAssert.Contains(history.Single(item => item.EventType == nameof(TextDeltaEvent)).PayloadJson, "Original reply");
        using JsonDocument attempt = JsonDocument.Parse(history.Single(item => item.EventType == "ReplyRegenerationStartedEvent").PayloadJson);
        Assert.AreEqual(question.Seq, attempt.RootElement.GetProperty("questionSeq").GetInt64());
        StringAssert.Contains(history[^1].PayloadJson, "model_provider_missing");
    }

    [TestMethod]
    [DataRow(false)]
    [DataRow(true)]
    public async Task TaskReply_RegenerationStreamsTextWithoutToolsAndKeepsOriginalStateAsync(bool cancel)
    {
        // Arrange
        using CancellationTokenSource deadline = new(TimeSpan.FromSeconds(15));
        TaskCompletionSource<JsonElement> requestReceived = new(TaskCreationOptions.RunContinuationsAsynchronously);
        TaskCompletionSource finish = new(TaskCreationOptions.RunContinuationsAsynchronously);
        WebApplicationBuilder builder = WebApplication.CreateSlimBuilder();
        builder.WebHost.UseUrls("http://127.0.0.1:0");
        await using WebApplication model = builder.Build();
        model.MapPost("/v1/chat/completions", async (HttpContext context) =>
        {
            using JsonDocument body = await JsonDocument.ParseAsync(context.Request.Body, cancellationToken: context.RequestAborted).ConfigureAwait(false);
            context.Response.ContentType = "text/event-stream";
            await context.Response.WriteAsync("data: {\"id\":\"alternate\",\"object\":\"chat.completion.chunk\",\"created\":1700000000,\"model\":\"reported-test-model\",\"choices\":[{\"index\":0,\"delta\":{\"role\":\"assistant\",\"content\":\"Alternate reply\"},\"finish_reason\":null}]}\n\n", context.RequestAborted).ConfigureAwait(false);
            await context.Response.Body.FlushAsync(context.RequestAborted).ConfigureAwait(false);
            requestReceived.TrySetResult(body.RootElement.Clone());
            await finish.Task.WaitAsync(context.RequestAborted).ConfigureAwait(false);
            await context.Response.WriteAsync("data: {\"id\":\"alternate\",\"object\":\"chat.completion.chunk\",\"created\":1700000000,\"model\":\"reported-test-model\",\"choices\":[],\"usage\":{\"prompt_tokens\":12,\"completion_tokens\":5,\"total_tokens\":17}}\n\ndata: [DONE]\n\n", context.RequestAborted).ConfigureAwait(false);
        });
        await model.StartAsync(deadline.Token).ConfigureAwait(false);
        ModelProviderConfig configuration = new("", "Local model", ModelApiFormat.OpenAIChatCompletions, $"{model.Urls.Single()}/v1", "test-model", true, DateTimeOffset.UtcNow)
        {
            AuthenticationMethod = ModelAuthenticationMethod.None,
        };
        using HttpResponseMessage configured = await this._client.PostAsJsonAsync("/api/models/providers", configuration, deadline.Token).ConfigureAwait(false);
        configured.EnsureSuccessStatusCode();

        ServiceCollection services = new();
        services.AddPeonyAISqliteStorage(Path.Combine(this._directory, "peonyai.db"));
        using ServiceProvider provider = services.BuildServiceProvider();
        FolderInfo folder = await provider.GetRequiredService<IFolderRepository>().UpsertFolderAsync(this._directory, "Replies").ConfigureAwait(false);
        ITaskRepository tasks = provider.GetRequiredService<ITaskRepository>();
        TaskRecord task = await tasks.CreateTaskAsync(folder.Id, "Replies", "peony", AgentExecutionMode.AutoHandle, "completed").ConfigureAwait(false);
        ITaskEventStore events = provider.GetRequiredService<ITaskEventStore>();
        await events.AppendTaskEventAsync(task.Id, "UserMessageEvent", """{"content":"Earlier question"}""").ConfigureAwait(false);
        await events.AppendTaskEventAsync(task.Id, nameof(TextDeltaEvent), """{"delta":"Earlier reply"}""").ConfigureAwait(false);
        TaskEventRecord earlierReply = await events.AppendTaskEventAsync(task.Id, nameof(RunCompletedEvent), "{}").ConfigureAwait(false);
        await events.AppendTaskEventAsync(task.Id, "UserMessageEvent", """{"content":"Latest question","contextFiles":["private.txt"]}""").ConfigureAwait(false);
        await events.AppendTaskEventAsync(task.Id, nameof(TextDeltaEvent), """{"delta":"Original reply"}""").ConfigureAwait(false);
        TaskEventRecord reply = await events.AppendTaskEventAsync(task.Id, nameof(RunCompletedEvent), "{}").ConfigureAwait(false);
        string route = $"/api/tasks/{task.Id:D}";
        string regenerateRoute = $"{route}/replies/{reply.Seq}/regenerate";

        try
        {
            // Act
            using HttpResponseMessage stale = await this._client.PostAsync($"{route}/replies/{earlierReply.Seq}/regenerate", null, deadline.Token).ConfigureAwait(false);
            using HttpResponseMessage started = await this._client.PostAsync(regenerateRoute, null, deadline.Token).ConfigureAwait(false);
            Assert.AreEqual(HttpStatusCode.Accepted, started.StatusCode);
            await WaitForEventAsync(nameof(TextDeltaEvent)).ConfigureAwait(false);
            JsonElement request = await requestReceived.Task.WaitAsync(deadline.Token).ConfigureAwait(false);
            using HttpResponseMessage duplicate = await this._client.PostAsync(regenerateRoute, null, deadline.Token).ConfigureAwait(false);
            using HttpResponseMessage followUp = await this._client.PostAsJsonAsync($"{route}/messages", new { prompt = "Follow-up" }, deadline.Token).ConfigureAwait(false);
            using HttpResponseMessage feedback = await this._client.PutAsJsonAsync($"{route}/replies/{reply.Seq}/feedback", new { feedback = "like" }, deadline.Token).ConfigureAwait(false);
            if (cancel)
            {
                using HttpResponseMessage cancelled = await this._client.PostAsync($"{route}/cancel", null, deadline.Token).ConfigureAwait(false);
                Assert.AreEqual(HttpStatusCode.OK, cancelled.StatusCode);
            }
            else
            {
                finish.TrySetResult();
            }

            // Assert
            TaskEventRecord terminal = await WaitForEventAsync(cancel ? nameof(RunFailedEvent) : nameof(RunCompletedEvent)).ConfigureAwait(false);
            Assert.AreEqual(HttpStatusCode.Conflict, stale.StatusCode);
            Assert.AreEqual(HttpStatusCode.Conflict, duplicate.StatusCode);
            Assert.AreEqual(HttpStatusCode.Conflict, followUp.StatusCode);
            Assert.AreEqual(HttpStatusCode.NoContent, feedback.StatusCode);
            Assert.IsFalse(request.TryGetProperty("tools", out _));
            Assert.DoesNotContain("private.txt", request.GetRawText());
            CollectionAssert.AreEqual(new[] { "Earlier question", "Earlier reply", "Latest question" }, request.GetProperty("messages").EnumerateArray()
                .Where(message => message.GetProperty("role").GetString() is "user" or "assistant")
                .Select(message => message.GetProperty("content").GetString()).ToArray());
            IReadOnlyList<TaskEventRecord> history = await events.ListTaskEventsAsync(task.Id, cancellationToken: deadline.Token).ConfigureAwait(false);
            Assert.HasCount(2, history.Where(item => item.EventType == "UserMessageEvent"));
            StringAssert.Contains(history.Single(item => item.Seq > reply.Seq && item.EventType == nameof(TextDeltaEvent)).PayloadJson, "Alternate reply");
            Assert.AreEqual(task, await tasks.GetTaskAsync(task.Id, deadline.Token).ConfigureAwait(false));
            if (cancel)
            {
                StringAssert.Contains(terminal.PayloadJson, "cancelled");
                Assert.IsFalse(history.Any(item => item.Seq > reply.Seq && item.EventType == nameof(RunCompletedEvent)));
            }
            else
            {
                using JsonDocument metadata = JsonDocument.Parse(terminal.PayloadJson);
                Assert.AreEqual("reported-test-model", metadata.RootElement.GetProperty("modelId").GetString());
                Assert.AreEqual(17L, metadata.RootElement.GetProperty("totalTokenCount").GetInt64());
                Assert.IsGreaterThanOrEqualTo(0L, metadata.RootElement.GetProperty("durationMilliseconds").GetInt64());
                Assert.IsGreaterThanOrEqualTo(DateTimeOffset.UnixEpoch, metadata.RootElement.GetProperty("timestamp").GetDateTimeOffset());
                using HttpResponseMessage alternateFeedback = await this._client.PutAsJsonAsync($"{route}/replies/{terminal.Seq}/feedback", new { feedback = "dislike" }, deadline.Token).ConfigureAwait(false);
                Assert.AreEqual(HttpStatusCode.NoContent, alternateFeedback.StatusCode);
                IReadOnlyList<TaskEventRecord> saved = await events.ListTaskEventsAsync(task.Id, reply.Seq, deadline.Token).ConfigureAwait(false);
                CollectionAssert.AreEqual(new[] { $"{{\"replySeq\":{reply.Seq},\"feedback\":\"like\"}}", $"{{\"replySeq\":{terminal.Seq},\"feedback\":\"dislike\"}}" },
                    saved.Where(item => item.EventType == "ReplyFeedbackChangedEvent").Select(item => item.PayloadJson).ToArray());
            }
        }
        finally
        {
            finish.TrySetResult();
        }

        async Task<TaskEventRecord> WaitForEventAsync(string eventType)
        {
            while (true)
            {
                IReadOnlyList<TaskEventRecord> history = await events.ListTaskEventsAsync(task.Id, reply.Seq, deadline.Token).ConfigureAwait(false);
                if (history.FirstOrDefault(item => item.EventType == eventType) is { } record)
                {
                    return record;
                }

                if (history.FirstOrDefault(item => item.EventType == nameof(RunFailedEvent)) is { } failure)
                {
                    Assert.Fail(failure.PayloadJson);
                }

                await Task.Delay(TimeSpan.FromMilliseconds(20), deadline.Token).ConfigureAwait(false);
            }
        }
    }

    [TestMethod]
    public async Task TaskReply_ResumingEventStreamClosesAnInterruptedRegenerationAsync()
    {
        // Arrange
        ServiceCollection services = new();
        services.AddPeonyAISqliteStorage(Path.Combine(this._directory, "peonyai.db"));
        using ServiceProvider provider = services.BuildServiceProvider();
        FolderInfo folder = await provider.GetRequiredService<IFolderRepository>().UpsertFolderAsync(this._directory, "Replies").ConfigureAwait(false);
        ITaskRepository tasks = provider.GetRequiredService<ITaskRepository>();
        TaskRecord task = await tasks.CreateTaskAsync(folder.Id, "Replies", "peony", AgentExecutionMode.AutoHandle, "completed").ConfigureAwait(false);
        ITaskEventStore events = provider.GetRequiredService<ITaskEventStore>();
        TaskEventRecord question = await events.AppendTaskEventAsync(task.Id, "UserMessageEvent", """{"content":"Question"}""").ConfigureAwait(false);
        await events.AppendTaskEventAsync(task.Id, nameof(TextDeltaEvent), """{"delta":"Original reply"}""").ConfigureAwait(false);
        await events.AppendTaskEventAsync(task.Id, nameof(RunCompletedEvent), "{}").ConfigureAwait(false);
        await events.AppendTaskEventAsync(task.Id, "ReplyRegenerationStartedEvent", JsonSerializer.Serialize(new { questionSeq = question.Seq })).ConfigureAwait(false);
        TaskEventRecord partial = await events.AppendTaskEventAsync(task.Id, nameof(TextDeltaEvent), """{"delta":"Partial alternate"}""").ConfigureAwait(false);
        using CancellationTokenSource deadline = new(TimeSpan.FromSeconds(15));

        // Act
        string route = $"/api/tasks/{task.Id:D}/events?afterSeq={partial.Seq}";
        for (int attempt = 0; attempt < 2; attempt++)
        {
            using HttpResponseMessage response = await this._client.GetAsync(route, HttpCompletionOption.ResponseHeadersRead, deadline.Token).ConfigureAwait(false);
            await using Stream stream = await response.Content.ReadAsStreamAsync(deadline.Token).ConfigureAwait(false);
            using StreamReader reader = new(stream);
            StringAssert.StartsWith(await reader.ReadLineAsync(deadline.Token).ConfigureAwait(false), "id: ");
            Assert.AreEqual("event: RunFailedEvent", await reader.ReadLineAsync(deadline.Token).ConfigureAwait(false));
            StringAssert.Contains(await reader.ReadLineAsync(deadline.Token).ConfigureAwait(false), "dependency_interrupted");
        }

        // Assert
        IReadOnlyList<TaskEventRecord> recovered = await events.ListTaskEventsAsync(task.Id, partial.Seq, deadline.Token).ConfigureAwait(false);
        Assert.HasCount(1, recovered);
        Assert.AreEqual(nameof(RunFailedEvent), recovered[0].EventType);
        Assert.AreEqual(task, await tasks.GetTaskAsync(task.Id, deadline.Token).ConfigureAwait(false));
    }

    [TestMethod]
    public async Task TaskReply_FeedbackPersistsChangesWithoutChangingTheExternalTaskAsync()
    {
        // Arrange
        ServiceCollection services = new();
        services.AddPeonyAISqliteStorage(Path.Combine(this._directory, "peonyai.db"));
        using ServiceProvider provider = services.BuildServiceProvider();
        FolderInfo folder = await provider.GetRequiredService<IFolderRepository>().UpsertFolderAsync(this._directory, "Feedback").ConfigureAwait(false);
        ITaskRepository tasks = provider.GetRequiredService<ITaskRepository>();
        TaskRecord task = await tasks.CreateTaskAsync(folder.Id, "Replies", "codex", AgentExecutionMode.AutoHandle, "completed").ConfigureAwait(false);
        TaskRecord other = await tasks.CreateTaskAsync(folder.Id, "Other", "codex", AgentExecutionMode.AutoHandle, "completed").ConfigureAwait(false);
        ITaskEventStore events = provider.GetRequiredService<ITaskEventStore>();
        await events.AppendTaskEventAsync(task.Id, "UserMessageEvent", """{"content":"Question"}""").ConfigureAwait(false);
        await events.AppendTaskEventAsync(task.Id, nameof(TextDeltaEvent), """{"delta":"External reply"}""").ConfigureAwait(false);
        TaskEventRecord reply = await events.AppendTaskEventAsync(task.Id, nameof(RunCompletedEvent), """{"summary":"Completed"}""").ConfigureAwait(false);
        string route = $"/api/tasks/{task.Id:D}/replies/{reply.Seq}";

        // Act
        using HttpResponseMessage like = await this._client.PutAsJsonAsync($"{route}/feedback", new { feedback = "like" }).ConfigureAwait(false);
        using HttpResponseMessage dislike = await this._client.PutAsJsonAsync($"{route}/feedback", new { feedback = "dislike" }).ConfigureAwait(false);
        using HttpResponseMessage cleared = await this._client.PutAsJsonAsync($"{route}/feedback", new { feedback = "none" }).ConfigureAwait(false);
        using HttpResponseMessage invalid = await this._client.PutAsJsonAsync($"{route}/feedback", new { feedback = "invalid" }).ConfigureAwait(false);
        using HttpResponseMessage wrongTask = await this._client.PutAsJsonAsync($"/api/tasks/{other.Id:D}/replies/{reply.Seq}/feedback", new { feedback = "like" }).ConfigureAwait(false);
        using HttpResponseMessage unsupported = await this._client.PostAsync($"{route}/regenerate", null).ConfigureAwait(false);
        using ServiceProvider reopened = services.BuildServiceProvider();
        IReadOnlyList<TaskEventRecord> history = await reopened.GetRequiredService<ITaskEventStore>().ListTaskEventsAsync(task.Id, reply.Seq).ConfigureAwait(false);

        // Assert
        Assert.AreEqual(HttpStatusCode.NoContent, like.StatusCode);
        Assert.AreEqual(HttpStatusCode.NoContent, dislike.StatusCode);
        Assert.AreEqual(HttpStatusCode.NoContent, cleared.StatusCode);
        Assert.AreEqual(HttpStatusCode.BadRequest, invalid.StatusCode);
        Assert.AreEqual(HttpStatusCode.NotFound, wrongTask.StatusCode);
        Assert.AreEqual(HttpStatusCode.Conflict, unsupported.StatusCode);
        Assert.AreEqual(task, await tasks.GetTaskAsync(task.Id).ConfigureAwait(false));
        Assert.HasCount(3, history);
        Assert.IsTrue(history.All(item => item.EventType == "ReplyFeedbackChangedEvent"));
        List<string?> feedbackValues = [];
        foreach (TaskEventRecord record in history)
        {
            using JsonDocument payload = JsonDocument.Parse(record.PayloadJson);
            Assert.AreEqual(reply.Seq, payload.RootElement.GetProperty("replySeq").GetInt64());
            feedbackValues.Add(payload.RootElement.GetProperty("feedback").GetString());
        }

        CollectionAssert.AreEqual(new[] { "like", "dislike", "none" }, feedbackValues);
    }

    [TestMethod]
    public async Task EventStream_ReplaysAfterSequenceAndFlushesLiveEventsAsync()
    {
        // Arrange
        ServiceCollection services = new();
        services.AddPeonyAISqliteStorage(Path.Combine(this._directory, "peonyai.db"));
        using ServiceProvider provider = services.BuildServiceProvider();
        FolderInfo folder = await provider.GetRequiredService<IFolderRepository>().UpsertFolderAsync(this._directory, "Stream").ConfigureAwait(false);
        TaskRecord task = await provider.GetRequiredService<ITaskRepository>().CreateTaskAsync(folder.Id, "Stream", "peony", AgentExecutionMode.AskBeforeEdit, "running").ConfigureAwait(false);
        TaskEventRecord first = await provider.GetRequiredService<ITaskEventStore>().AppendTaskEventAsync(task.Id, "TextDeltaEvent", "{\"delta\":\"first\"}").ConfigureAwait(false);
        TaskEventRecord second = await provider.GetRequiredService<ITaskEventStore>().AppendTaskEventAsync(task.Id, "TextDeltaEvent", "{\"delta\":\"second\"}").ConfigureAwait(false);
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
        string? liveSeparator = await reader.ReadLineAsync(cancellation.Token).ConfigureAwait(false);
        string? failureId = await reader.ReadLineAsync(cancellation.Token).ConfigureAwait(false);
        string? failureEvent = await reader.ReadLineAsync(cancellation.Token).ConfigureAwait(false);
        string? failureData = await reader.ReadLineAsync(cancellation.Token).ConfigureAwait(false);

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
        Assert.AreEqual("event: UserMessageEvent", liveEvent);
        Assert.IsNotNull(liveData);
        StringAssert.StartsWith(liveData, "data: ");
        using JsonDocument message = JsonDocument.Parse(liveData["data: ".Length..]);
        Assert.AreEqual("continue", message.RootElement.GetProperty("content").GetString());
        Assert.AreEqual(string.Empty, liveSeparator);
        Assert.IsNotNull(failureId);
        StringAssert.StartsWith(failureId, "id: ");
        Assert.AreEqual("event: RunFailedEvent", failureEvent);
        Assert.IsNotNull(failureData);
        StringAssert.Contains(failureData, "model_provider_missing");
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
