// Copyright (c) ShuaiHua Du. All rights reserved.

using PeonyAI.Abstractions.Agents;
using PeonyAI.Abstractions.Extensions;
using PeonyAI.Abstractions.Folders;
using PeonyAI.Abstractions.Models;
using PeonyAI.Abstractions.Profiles;
using PeonyAI.Storage;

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
    public async Task UpsertProfileAsync_SwitchesActiveProfileAsync()
    {
        // Arrange
        UserProfile second = new("work-profile", "Analyst", "商业分析", "formal", "Focus on data.", true, DateTimeOffset.UtcNow);

        // Act
        await this._store.UpsertProfileAsync(second).ConfigureAwait(false);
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
        TaskRecord task = await this._store.CreateTaskAsync(folder.Id, "汇总报告", "peony", ExecutionMode.AskBeforeEdit).ConfigureAwait(false);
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
        ModelProviderConfig provider = new("claude-main", "Claude", ModelProviderKind.ClaudeMessages, null, "claude-sonnet-4-5", true, DateTimeOffset.UtcNow);
        McpServerDefinition mcp = new("mcp-fs", "Filesystem", McpTransportType.Stdio, "npx -y @modelcontextprotocol/server-filesystem", true, DateTimeOffset.UtcNow);
        ScheduleDefinition schedule = new("sch-weekly", "周五周报", "每周五 17:30", "peony", folder.Id, "生成本周周报", true, null, DateTimeOffset.UtcNow);

        // Act
        await this._store.UpsertModelProviderAsync(provider).ConfigureAwait(false);
        await this._store.UpsertMcpServerAsync(mcp).ConfigureAwait(false);
        await this._store.UpsertScheduleAsync(schedule).ConfigureAwait(false);
        await this._store.RecordScheduleRunAsync(schedule.Id, "success", "生成周报草稿.md").ConfigureAwait(false);

        IReadOnlyList<ModelProviderConfig> providers = await this._store.ListModelProvidersAsync().ConfigureAwait(false);
        IReadOnlyList<McpServerDefinition> servers = await this._store.ListMcpServersAsync().ConfigureAwait(false);
        IReadOnlyList<ScheduleDefinition> schedules = await this._store.ListSchedulesAsync().ConfigureAwait(false);
        IReadOnlyList<ScheduleRunRecord> runs = await this._store.ListScheduleRunsAsync().ConfigureAwait(false);

        // Assert
        Assert.AreEqual(1, providers.Count);
        Assert.AreEqual(ModelProviderKind.ClaudeMessages, providers[0].Kind);
        Assert.AreEqual(1, servers.Count);
        Assert.AreEqual(McpTransportType.Stdio, servers[0].TransportType);
        Assert.AreEqual(1, schedules.Count);
        Assert.AreEqual("生成周报草稿.md", schedules[0].LastRunSummary);
        Assert.AreEqual(1, runs.Count);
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
