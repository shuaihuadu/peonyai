// Copyright (c) ShuaiHua Du. All rights reserved.

namespace PeonyAI.Tests;

[TestClass]
public sealed class PeonySqliteStoreTests
{
    private string _tempDirectory = string.Empty;
    private PeonySqliteStore _store = null!;

    [TestInitialize]
    public async Task InitializeAsync()
    {
        this._tempDirectory = Path.Combine(Path.GetTempPath(), $"peonyai-test-{Guid.NewGuid():N}");
        Directory.CreateDirectory(this._tempDirectory);
        this._store = new PeonySqliteStore(Path.Combine(this._tempDirectory, "peonyai.db"));
        await this._store.InitializeAsync().ConfigureAwait(false);
    }

    [TestCleanup]
    public void Cleanup()
    {
        Microsoft.Data.Sqlite.SqliteConnection.ClearAllPools();
        if (Directory.Exists(this._tempDirectory))
        {
            Directory.Delete(this._tempDirectory, recursive: true);
        }
    }

    [TestMethod]
    public async Task InitializeAsync_SeedsDefaultProfileAndBuiltInSkillPathAsync()
    {
        // Arrange & Act
        IReadOnlyList<UserProfile> profiles = await this._store.ListProfilesAsync().ConfigureAwait(false);
        IReadOnlyList<SkillPathRecord> skillPaths = await this._store.ListSkillPathsAsync().ConfigureAwait(false);

        // Assert
        Assert.AreEqual(1, profiles.Count);
        Assert.IsTrue(profiles[0].IsActive);
        Assert.AreEqual(1, skillPaths.Count);
        Assert.IsTrue(skillPaths[0].BuiltIn);
        Assert.IsTrue(skillPaths[0].Enabled);
    }

    [TestMethod]
    public async Task UpdateProfileAsync_SwitchesActiveProfileAsync()
    {
        // Arrange
        UserProfile second = new("work-profile", "Analyst", "商业分析", "formal", "Focus on data.", true, DateTimeOffset.UtcNow);

        // Act
        using WorkspaceService service = new(this._store, this._store, this._store);
        await service.UpdateProfileAsync(second.Id, second, CancellationToken.None).ConfigureAwait(false);
        IReadOnlyList<UserProfile> profiles = await this._store.ListProfilesAsync().ConfigureAwait(false);

        // Assert
        Assert.AreEqual(2, profiles.Count);
        Assert.AreEqual("work-profile", profiles.Single(static p => p.IsActive).Id);
    }

    [TestMethod]
    public async Task FolderTaskAndEventLifecycle_PersistsAndQueriesAfterSeqAsync()
    {
        // Arrange
        FolderInfo folder = await this._store.UpsertFolderAsync(this._tempDirectory, "DemoFolder").ConfigureAwait(false);

        // Act
        TaskRecord task = await this._store.CreateTaskAsync(folder.Id, "汇总报告", "peony", AgentExecutionMode.AskBeforeEdit, "running").ConfigureAwait(false);
        TaskEventRecord first = await this._store.AppendTaskEventAsync(task.Id, "StepUpdatedEvent", """{"stepId":"s1"}""").ConfigureAwait(false);
        TaskEventRecord second = await this._store.AppendTaskEventAsync(task.Id, "TextDeltaEvent", """{"delta":"ok"}""").ConfigureAwait(false);
        await this._store.UpdateTaskStateAsync(task.Id, "completed", "ext-session-1").ConfigureAwait(false);

        TaskRecord? reloaded = await this._store.GetTaskAsync(task.Id).ConfigureAwait(false);
        IReadOnlyList<TaskEventRecord> deltaEvents = await this._store.ListTaskEventsAsync(task.Id, first.Seq).ConfigureAwait(false);

        // Assert
        Assert.IsNotNull(reloaded);
        Assert.AreEqual("completed", reloaded.Status);
        Assert.AreEqual("ext-session-1", reloaded.ExternalSessionId);
        Assert.AreEqual(1, deltaEvents.Count);
        Assert.AreEqual(second.Seq, deltaEvents[0].Seq);
    }

    [TestMethod]
    public async Task ModelProvidersMcpAndSchedules_RoundTripSuccessfullyAsync()
    {
        // Arrange
        FolderInfo folder = await this._store.UpsertFolderAsync(this._tempDirectory, "Work").ConfigureAwait(false);
        ModelProviderConfig provider = new("claude-main", "Claude", ModelProviderType.ClaudeMessages, null, "claude-sonnet-4-5", true, DateTimeOffset.UtcNow);
        McpServerDefinition mcp = new("mcp-fs", "Filesystem", McpTransportType.Stdio, "npx -y @modelcontextprotocol/server-filesystem", true, DateTimeOffset.UtcNow);
        ScheduleDefinition schedule = new("sch-weekly", "周五周报", "每周五 17:30", "peony", folder.Id, "生成本周周报", true, null, DateTimeOffset.UtcNow);

        // Act
        await this._store.UpsertModelProviderAsync(provider).ConfigureAwait(false);
        await this._store.UpsertMcpServerAsync(mcp).ConfigureAwait(false);
        await this._store.UpsertScheduleAsync(schedule).ConfigureAwait(false);
        ScheduleRunRecord run = new("run", schedule.Id, "success", "生成周报草稿.md", DateTimeOffset.UtcNow);
        await this._store.RecordScheduleRunAsync(run, run.Summary, run.ExecutedAt).ConfigureAwait(false);

        IReadOnlyList<ModelProviderConfig> providers = await this._store.ListModelProvidersAsync().ConfigureAwait(false);
        IReadOnlyList<McpServerDefinition> servers = await this._store.ListMcpServersAsync().ConfigureAwait(false);
        IReadOnlyList<ScheduleDefinition> schedules = await this._store.ListSchedulesAsync().ConfigureAwait(false);
        IReadOnlyList<ScheduleRunRecord> runs = await this._store.ListScheduleRunsAsync().ConfigureAwait(false);

        // Assert
        Assert.AreEqual(1, providers.Count);
        Assert.AreEqual(ModelProviderType.ClaudeMessages, providers[0].Type);
        Assert.AreEqual(1, servers.Count);
        Assert.AreEqual(McpTransportType.Stdio, servers[0].TransportType);
        Assert.AreEqual(1, schedules.Count);
        Assert.AreEqual("生成周报草稿.md", schedules[0].LastRunSummary);
        Assert.AreEqual(1, runs.Count);
    }

    [TestMethod]
    public async Task TaskExecution_PersistsCompleteUserMessagesBeforeOutputAndReplaysHistoryAsync()
    {
        // Arrange
        FolderInfo folder = await this._store.UpsertFolderAsync(this._tempDirectory, "Workspace").ConfigureAwait(false);
        TaskRecord task = await this._store.CreateTaskAsync(folder.Id, "Short title", "missing-agent", AgentExecutionMode.PlanOnly, "running").ConfigureAwait(false);
        string[] prompts = ["A complete first message longer than the task title limit.\nSecond line.", "A complete follow-up message."];
        string[] files = [Path.Combine(this._tempDirectory, "report.md")];
        using CancellationTokenSource timeout = new(TimeSpan.FromSeconds(10));
        long afterSeq = 0;

        // Act
        foreach (string prompt in prompts)
        {
            await this._store.UpdateTaskStateAsync(task.Id, task.Status, null, timeout.Token).ConfigureAwait(false);
            TaskExecutionCoordinator coordinator = new(this._store, this._store, new AgentRegistry([]));
            coordinator.StartRun(new AgentRunRequest(task.Id, this._tempDirectory, prompt, AgentExecutionMode.PlanOnly, ContextFiles: files), "missing-agent");
            await foreach (TaskEventRecord item in coordinator.SubscribeAsync(task.Id, afterSeq, timeout.Token).ConfigureAwait(false))
            {
                afterSeq = item.Seq;
                if (item.EventType == "RunFailedEvent")
                {
                    break;
                }
            }

            while ((await this._store.GetTaskAsync(task.Id, timeout.Token).ConfigureAwait(false))?.Status != "failed")
            {
                await Task.Delay(TimeSpan.FromMilliseconds(10), timeout.Token).ConfigureAwait(false);
            }
        }

        PeonySqliteStore reopened = new(Path.Combine(this._tempDirectory, "peonyai.db"));
        TaskExecutionCoordinator replay = new(reopened, reopened, new AgentRegistry([]));
        List<TaskEventRecord> history = [];
        await foreach (TaskEventRecord item in replay.SubscribeAsync(task.Id, 0, timeout.Token).ConfigureAwait(false))
        {
            history.Add(item);
            if (item.Seq == afterSeq)
            {
                break;
            }
        }

        // Assert
        Assert.AreEqual(4, history.Count);
        for (int index = 0; index < prompts.Length; index++)
        {
            TaskEventRecord message = history[index * 2];
            Assert.AreEqual("UserMessageEvent", message.EventType);
            Assert.AreEqual("RunFailedEvent", history[index * 2 + 1].EventType);
            using System.Text.Json.JsonDocument payload = System.Text.Json.JsonDocument.Parse(message.PayloadJson);
            Assert.AreEqual(prompts[index], payload.RootElement.GetProperty("content").GetString());
            Assert.AreEqual(files[0], payload.RootElement.GetProperty("contextFiles")[0].GetString());
            Assert.IsTrue(message.Seq < history[index * 2 + 1].Seq);
        }
    }

    [TestMethod]
    public async Task AzureAuthentication_RoundTripsMetadataAndClearsUnusedFieldsAsync()
    {
        // Arrange
        ModelProviderConfig provider = new("azure", "Azure", ModelProviderType.AzureOpenAI,
            "https://resource.openai.azure.com", "deployment", true, DateTimeOffset.UtcNow)
        {
            AuthenticationMethod = ModelAuthenticationMethod.ClientSecret,
            TenantId = "11111111-1111-1111-1111-111111111111",
            ClientId = "22222222-2222-2222-2222-222222222222",
        };

        // Act
        await this._store.UpsertModelProviderAsync(provider).ConfigureAwait(false);
        ModelProviderConfig first = (await this._store.ListModelProvidersAsync().ConfigureAwait(false)).Single();
        await this._store.UpsertModelProviderAsync(provider with
        {
            AuthenticationMethod = ModelAuthenticationMethod.AzureCli,
            ClientId = null,
            SubscriptionId = "33333333-3333-3333-3333-333333333333",
        }).ConfigureAwait(false);
        await this._store.InitializeAsync().ConfigureAwait(false);
        ModelProviderConfig cli = (await this._store.ListModelProvidersAsync().ConfigureAwait(false)).Single();
        await this._store.UpsertModelProviderAsync(provider with
        {
            AuthenticationMethod = ModelAuthenticationMethod.ApiKey,
            TenantId = null,
            ClientId = null,
        }).ConfigureAwait(false);
        await this._store.InitializeAsync().ConfigureAwait(false);
        ModelProviderConfig second = (await this._store.ListModelProvidersAsync().ConfigureAwait(false)).Single();

        // Assert
        Assert.AreEqual(provider.AuthenticationMethod, first.AuthenticationMethod);
        Assert.AreEqual(provider.TenantId, first.TenantId);
        Assert.AreEqual(provider.ClientId, first.ClientId);
        Assert.AreEqual(ModelAuthenticationMethod.AzureCli, cli.AuthenticationMethod);
        Assert.AreEqual(provider.TenantId, cli.TenantId);
        Assert.AreEqual("33333333-3333-3333-3333-333333333333", cli.SubscriptionId);
        Assert.IsNull(cli.ClientId);
        Assert.AreEqual(ModelAuthenticationMethod.ApiKey, second.AuthenticationMethod);
        Assert.IsNull(second.TenantId);
        Assert.IsNull(second.ClientId);
        Assert.IsNull(second.SubscriptionId);
        Assert.AreEqual(provider.DefaultModel, second.DefaultModel);
    }

    [TestMethod]
    public async Task InitializeAsync_AddsAuthenticationColumnsWithoutLosingExistingProvidersAsync()
    {
        // Arrange
        string databasePath = Path.Combine(this._tempDirectory, "existing.db");
        await using (Microsoft.Data.Sqlite.SqliteConnection connection = new($"Data Source={databasePath}"))
        {
            await connection.OpenAsync().ConfigureAwait(false);
            await using Microsoft.Data.Sqlite.SqliteCommand command = connection.CreateCommand();
            command.CommandText = """
                CREATE TABLE model_providers (id TEXT PRIMARY KEY, name TEXT NOT NULL, provider_kind TEXT NOT NULL,
                    base_url TEXT NULL, default_model TEXT NOT NULL, enabled INTEGER NOT NULL, updated_at TEXT NOT NULL);
                INSERT INTO model_providers VALUES ('existing', 'Existing', 'OpenAICompatible', NULL, 'local-model', 1, '2026-12-08T00:00:00+00:00');
                PRAGMA user_version = 2;
                """;
            await command.ExecuteNonQueryAsync().ConfigureAwait(false);
        }

        PeonySqliteStore store = new(databasePath);

        // Act
        await store.InitializeAsync().ConfigureAwait(false);
        await store.InitializeAsync().ConfigureAwait(false);
        IReadOnlyList<ModelProviderConfig> providers = await store.ListModelProvidersAsync().ConfigureAwait(false);

        // Assert
        Assert.AreEqual(1, providers.Count);
        Assert.AreEqual("existing", providers[0].Id);
        Assert.AreEqual("local-model", providers[0].DefaultModel);
        Assert.AreEqual(ModelAuthenticationMethod.ApiKey, providers[0].AuthenticationMethod);
        Assert.IsNull(providers[0].TenantId);
        Assert.IsNull(providers[0].ClientId);
        Assert.IsNull(providers[0].SubscriptionId);
        Assert.AreEqual(0, Directory.GetFiles(this._tempDirectory, "existing.db.legacy-*.bak").Length);
    }

    [TestMethod]
    public async Task InitializeAsync_ArchivesIncompatibleLegacyDatabaseAndCreatesV2SchemaAsync()
    {
        // Arrange
        string legacyDbPath = Path.Combine(this._tempDirectory, "legacy.db");
        await using (Microsoft.Data.Sqlite.SqliteConnection legacyConn = new($"Data Source={legacyDbPath}"))
        {
            await legacyConn.OpenAsync().ConfigureAwait(false);
            await using Microsoft.Data.Sqlite.SqliteCommand cmd = legacyConn.CreateCommand();
            cmd.CommandText = "CREATE TABLE tasks (id TEXT PRIMARY KEY, title TEXT NOT NULL);";
            await cmd.ExecuteNonQueryAsync().ConfigureAwait(false);
        }

        Microsoft.Data.Sqlite.SqliteConnection.ClearAllPools();
        PeonySqliteStore migratedStore = new(legacyDbPath);

        // Act
        await migratedStore.InitializeAsync().ConfigureAwait(false);
        IReadOnlyList<TaskRecord> tasks = await migratedStore.ListTasksAsync().ConfigureAwait(false);
        string[] backups = Directory.GetFiles(this._tempDirectory, "legacy.db.legacy-*.bak");

        // Assert
        Assert.AreEqual(0, tasks.Count);
        Assert.AreEqual(1, backups.Length);
    }
}
