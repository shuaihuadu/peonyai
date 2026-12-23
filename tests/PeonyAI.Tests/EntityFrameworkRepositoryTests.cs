// Copyright (c) ShuaiHua Du. All rights reserved.

using System.Diagnostics;
using System.Runtime.CompilerServices;
using System.Text.Json;
using System.Threading.Channels;
using Microsoft.Data.Sqlite;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Infrastructure;
using Microsoft.EntityFrameworkCore.Metadata;
using Microsoft.EntityFrameworkCore.Migrations;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Logging;
using PeonyAI.Api.Extensions;
using PeonyAI.Persistence.EntityFrameworkCore;
using PeonyAI.Persistence.EntityFrameworkCore.PostgreSql;
using PeonyAI.Persistence.EntityFrameworkCore.SqlServer;
using PeonyAI.Persistence.EntityFrameworkCore.Sqlite;
using SqliteContext = PeonyAI.Persistence.EntityFrameworkCore.Sqlite.SqliteWorkspaceContext;

namespace PeonyAI.Tests;

[TestClass]
public sealed class EntityFrameworkRepositoryTests
{
    private string _directory = string.Empty;
    private string _databasePath = string.Empty;
    private ServiceProvider _provider = null!;

    [TestInitialize]
    public async Task InitializeAsync()
    {
        this._directory = Path.Combine(Path.GetTempPath(), $"peonyai-ef-{Guid.CreateVersion7():N}");
        Directory.CreateDirectory(this._directory);
        this._databasePath = Path.Combine(this._directory, "peonyai.db");
        await InitializeDatabaseAsync(this._directory).ConfigureAwait(false);
        ServiceCollection services = new();
        services.AddPeonyAISqliteStorage(this._databasePath);
        this._provider = services.BuildServiceProvider();
    }

    [TestCleanup]
    public void Cleanup()
    {
        this._provider?.Dispose();
        SqliteConnection.ClearAllPools();
        if (Directory.Exists(this._directory))
        {
            Directory.Delete(this._directory, recursive: true);
        }
    }

    [TestMethod]
    public async Task TaskPins_OrderBeforePaginationAndPersistAsync()
    {
        // Arrange
        ITaskRepository tasks = this._provider.GetRequiredService<ITaskRepository>();
        TaskRecord first = await tasks.CreateTaskAsync(null, "First", "peony-agent", AgentExecutionMode.AskBeforeEdit, "completed").ConfigureAwait(false);
        TaskRecord second = await tasks.CreateTaskAsync(null, "Second", "peony-agent", AgentExecutionMode.AskBeforeEdit, "completed").ConfigureAwait(false);
        TaskRecord latest = await tasks.CreateTaskAsync(null, "Latest", "peony-agent", AgentExecutionMode.AskBeforeEdit, "completed").ConfigureAwait(false);

        // Act
        await Task.WhenAll(tasks.SetTaskPinnedAsync(first.Id, true), tasks.SetTaskPinnedAsync(second.Id, true)).ConfigureAwait(false);
        IReadOnlyList<TaskRecord> concurrentlyPinned = await tasks.ListTasksAsync().ConfigureAwait(false);
        Assert.AreNotEqual(concurrentlyPinned[0].PinOrder, concurrentlyPinned[1].PinOrder);
        Assert.IsTrue(await tasks.SetTaskPinnedAsync(first.Id, true).ConfigureAwait(false));
        Assert.IsTrue(await tasks.SetTaskPinnedAsync(second.Id, true).ConfigureAwait(false));
        await tasks.UpdateTaskStateAsync(first.Id, "completed").ConfigureAwait(false);

        // Assert
        ServiceCollection services = new();
        services.AddPeonyAISqliteStorage(this._databasePath);
        await using ServiceProvider reopened = services.BuildServiceProvider();
        ITaskRepository stored = reopened.GetRequiredService<ITaskRepository>();
        Assert.AreEqual(second.Id, (await stored.ListTaskPageAsync(1, 1).ConfigureAwait(false)).Items.Single().Id);
        Assert.AreEqual(first.Id, (await stored.ListTaskPageAsync(2, 1).ConfigureAwait(false)).Items.Single().Id);
        Assert.IsTrue(await stored.SetTaskPinnedAsync(second.Id, false).ConfigureAwait(false));
        CollectionAssert.AreEqual(new[] { first.Id, latest.Id, second.Id }, (await stored.ListTasksAsync().ConfigureAwait(false)).Select(task => task.Id).ToArray());
    }

    [TestMethod]
    [DataRow("[")]
    [DataRow("[]")]
    [DataRow("null")]
    [DataRow("{\"folderId\":123,\"path\":true}")]
    public async Task DefaultWorkspace_ReturnsNullForUnreadableSettingsAsync(string raw)
    {
        // Arrange
        IAppSettingsStore settings = this._provider.GetRequiredService<IAppSettingsStore>();
        IFolderRepository folders = this._provider.GetRequiredService<IFolderRepository>();
        using WorkspaceService service = new(this._provider.GetRequiredService<IProfileRepository>(), folders, settings);
        await settings.SetSettingAsync("default_workspace", raw).ConfigureAwait(false);

        // Act
        FolderInfo? folder = await service.GetDefaultWorkspaceAsync(CancellationToken.None).ConfigureAwait(false);

        // Assert
        Assert.IsNull(folder);
    }

    [TestMethod]
    public async Task DefaultWorkspace_RegistersValidPathWhenFolderIdIsUnreadableAsync()
    {
        // Arrange
        IAppSettingsStore settings = this._provider.GetRequiredService<IAppSettingsStore>();
        IFolderRepository folders = this._provider.GetRequiredService<IFolderRepository>();
        using WorkspaceService service = new(this._provider.GetRequiredService<IProfileRepository>(), folders, settings);
        await settings.SetSettingAsync("default_workspace", JsonSerializer.Serialize(new { folderId = 123, path = this._directory })).ConfigureAwait(false);

        // Act
        FolderInfo? folder = await service.GetDefaultWorkspaceAsync(CancellationToken.None).ConfigureAwait(false);

        // Assert
        Assert.IsNotNull(folder);
        Assert.AreEqual(this._directory, folder.Path);
        Assert.AreEqual(folder, await folders.GetFolderAsync(folder.Id).ConfigureAwait(false));
    }

    [TestMethod]
    public async Task PeonyDefinition_InitializesYamlAndPreservesEditsAcrossInitializationAsync()
    {
        // Arrange
        IUserDefinedAgentRepository agents = this._provider.GetRequiredService<IUserDefinedAgentRepository>();
        AgentService service = new(agents, new AgentRegistry([]), new AgentRuntimeInstaller());
        Assert.IsTrue(await agents.DeleteUserDefinedAgentAsync("peony-agent").ConfigureAwait(false));
        UserDefinedAgent custom = new("custom-existing", "Existing", "", "#123456", null, null, "existing instructions", [], DateTimeOffset.UtcNow);
        await agents.UpsertUserDefinedAgentAsync(custom).ConfigureAwait(false);

        // Act
        await InitializeDatabaseAsync(this._directory).ConfigureAwait(false);
        await service.InitializeAsync().ConfigureAwait(false);
        UserDefinedAgent defaults = (await agents.ListUserDefinedAgentsAsync().ConfigureAwait(false)).Single(agent => agent.Id == "peony-agent");
        UserDefinedAgent changed = defaults with
        {
            Name = "我的 Peony",
            Instructions = "## 自定义原则\n\n保留我的修改。\n",
            ModelProviderId = "configured-provider",
            ModelId = "configured-model",
            SkillIds = ["alpha", "beta"],
        };
        await service.UpdateUserDefinedAsync("peony-agent", changed, CancellationToken.None).ConfigureAwait(false);
        await InitializeDatabaseAsync(this._directory).ConfigureAwait(false);
        AgentService restarted = new(agents, new AgentRegistry([]), new AgentRuntimeInstaller());
        await restarted.InitializeAsync().ConfigureAwait(false);
        IReadOnlyList<UserDefinedAgent> definitions = await agents.ListUserDefinedAgentsAsync().ConfigureAwait(false);
        UserDefinedAgent loaded = definitions.Single(agent => agent.Id == "peony-agent");
        bool deleted = await restarted.DeleteUserDefinedAsync("peony-agent", CancellationToken.None).ConfigureAwait(false);

        // Assert
        Assert.AreEqual("Peony Agent", defaults.Name);
        StringAssert.Contains(defaults.Instructions, "## 工作原则\n\n");
        Assert.HasCount(0, defaults.SkillIds);
        Assert.AreEqual("peony-agent", defaults.Id);
        Assert.AreNotEqual(default, defaults.UpdatedAt);
        Assert.HasCount(2, definitions);
        Assert.AreEqual(custom.Instructions, definitions.Single(agent => agent.Id == custom.Id).Instructions);
        Assert.AreEqual(changed.Name, loaded.Name);
        Assert.AreEqual(changed.Instructions, loaded.Instructions);
        Assert.AreEqual(changed.ModelProviderId, loaded.ModelProviderId);
        Assert.AreEqual(changed.ModelId, loaded.ModelId);
        CollectionAssert.AreEqual(changed.SkillIds.ToArray(), loaded.SkillIds.ToArray());
        Assert.IsFalse(deleted);
    }

    [TestMethod]
    [DataRow(null, "Microsoft.EntityFrameworkCore.Sqlite")]
    [DataRow("sqlSERVER", "Microsoft.EntityFrameworkCore.SqlServer")]
    [DataRow("PostgreSql", "Npgsql.EntityFrameworkCore.PostgreSQL")]
    public async Task ConfiguredStorage_RegistersSelectedFactoryAndSharedRepositoriesAsync(string? selectedProvider, string expectedProvider)
    {
        // Arrange
        string connectionString = selectedProvider == "PostgreSql"
            ? "Host=localhost;Database=peonyai_test"
            : "Server=localhost;Database=peonyai_test;Integrated Security=True";
        IConfiguration configuration = new ConfigurationBuilder().AddInMemoryCollection(new Dictionary<string, string?>
        {
            ["PeonyAI:Database:Provider"] = selectedProvider,
            ["PeonyAI:Database:ConnectionString"] = connectionString,
        }).Build();
        ServiceCollection services = new();
        services.AddPeonyAIStorage(configuration, Path.Combine(this._directory, "configured", "workspace.db"));
        using ServiceProvider provider = services.BuildServiceProvider(new ServiceProviderOptions { ValidateScopes = true, ValidateOnBuild = true });

        // Act
        using PeonyAIDbContext context = expectedProvider switch
        {
            "Microsoft.EntityFrameworkCore.Sqlite" => provider.GetRequiredService<IDbContextFactory<SqliteContext>>().CreateDbContext(),
            "Microsoft.EntityFrameworkCore.SqlServer" => provider.GetRequiredService<IDbContextFactory<SqlServerWorkspaceContext>>().CreateDbContext(),
            _ => provider.GetRequiredService<IDbContextFactory<PostgreSqlWorkspaceContext>>().CreateDbContext(),
        };

        // Assert
        Assert.AreEqual(expectedProvider, context.Database.ProviderName);
        Assert.IsNotNull(provider.GetRequiredService<DatabaseMigrator>());
        Type[] repositories =
        [
            typeof(IProfileRepository), typeof(IModelProviderRepository), typeof(IUserDefinedAgentRepository),
            typeof(IFolderRepository), typeof(ITaskRepository), typeof(ITaskEventStore), typeof(IFileChangeRepository),
            typeof(ISkillPathRepository), typeof(IMcpServerRepository), typeof(IScheduleRepository), typeof(IAppSettingsStore),
        ];
        HashSet<object> implementations = [];
        foreach (Type repository in repositories)
        {
            object implementation = provider.GetRequiredService(repository);
            Assert.AreSame(implementation, provider.GetRequiredService(repository));
            Assert.AreEqual("PeonyAI.Persistence.EntityFrameworkCore", implementation.GetType().Namespace);
            Assert.IsTrue(implementations.Add(implementation));
        }

        if (selectedProvider is null)
        {
            await provider.GetRequiredService<DatabaseMigrator>().MigrateAsync().ConfigureAwait(false);
            Assert.HasCount(0, await provider.GetRequiredService<IProfileRepository>().ListProfilesAsync().ConfigureAwait(false));
            await provider.GetRequiredService<IAppSettingsStore>().SetSettingAsync("theme", "\"dark\"").ConfigureAwait(false);
            Assert.AreEqual("\"dark\"", await provider.GetRequiredService<IAppSettingsStore>().GetSettingAsync("theme").ConfigureAwait(false));
        }
    }

    [TestMethod]
    [DataRow("Unknown", null)]
    [DataRow("SqlServer", null)]
    [DataRow("PostgreSql", null)]
    [DataRow("SqlServer", "Server=localhost;Password=sentinel-secret")]
    [DataRow("PostgreSql", "Host=localhost;Password=sentinel-secret")]
    [DataRow("SqlServer", "Unknown=sentinel-secret")]
    [DataRow("PostgreSql", "Unknown=sentinel-secret")]
    public void ConfiguredStorage_RejectsInvalidConfigurationWithoutExposingCredentials(string selectedProvider, string? connectionString)
    {
        // Arrange
        IConfiguration configuration = new ConfigurationBuilder().AddInMemoryCollection(new Dictionary<string, string?>
        {
            ["PEONYAI_DATABASE_PROVIDER"] = selectedProvider,
            ["PEONYAI_DATABASE_CONNECTION_STRING"] = connectionString,
        }).Build();
        ServiceCollection services = new();

        // Act
        InvalidOperationException exception = Assert.Throws<InvalidOperationException>(
            () => services.AddPeonyAIStorage(configuration, Path.Combine(this._directory, "invalid.db")));

        // Assert
        Assert.IsFalse(exception.ToString().Contains("sentinel-secret", StringComparison.Ordinal));
        Assert.IsFalse(File.Exists(Path.Combine(this._directory, "invalid.db")));
    }

    [TestMethod]
    public async Task MigrateAndInitializeAsync_CreateDatabaseAndPreserveExistingSeedsAsync()
    {
        // Arrange
        string directory = Path.Combine(this._directory, "new");
        string path = Path.Combine(directory, "peonyai.db");
        DbContextOptions<SqliteContext> options = new DbContextOptionsBuilder<SqliteContext>().UseSqlite($"Data Source={path}").Options;
        DatabaseMigrator migrator = new(new DelegateDbContextFactory(() => new SqliteContext(options)));
        ServiceCollection services = new();
        services.AddPeonyAISqliteStorage(path);
        using ServiceProvider provider = services.BuildServiceProvider();

        // Act
        DatabaseMigrationResult first = await migrator.MigrateAsync().ConfigureAwait(false);
        Assert.HasCount(0, await provider.GetRequiredService<IProfileRepository>().ListProfilesAsync().ConfigureAwait(false));
        await InitializeDatabaseAsync(directory).ConfigureAwait(false);
        Assert.HasCount(1, await provider.GetRequiredService<IProfileRepository>().ListProfilesAsync().ConfigureAwait(false));
        await InitializeDatabaseAsync(directory).ConfigureAwait(false);
        UserProfile profile = (await provider.GetRequiredService<IProfileRepository>().ListProfilesAsync().ConfigureAwait(false)).Single();
        UserProfile updatedProfile = await provider.GetRequiredService<IProfileRepository>().UpsertProfileAsync(profile with { Name = "Updated" }).ConfigureAwait(false);
        SkillPathRecord skill = (await provider.GetRequiredService<ISkillPathRepository>().ListSkillPathsAsync().ConfigureAwait(false)).Single();
        await provider.GetRequiredService<ISkillPathRepository>().SetSkillPathEnabledAsync(skill.Id, false).ConfigureAwait(false);
        await InitializeDatabaseAsync(directory).ConfigureAwait(false);
        DatabaseMigrationResult repeated = await migrator.MigrateAsync().ConfigureAwait(false);

        // Assert
        Assert.IsTrue(first.DatabaseCreated);
        Assert.IsFalse(first.IsUpToDate);
        Assert.HasCount(3, first.AppliedMigrations);
        Assert.AreEqual(3, first.TotalAppliedInDatabase);
        Assert.IsFalse(repeated.DatabaseCreated);
        Assert.IsTrue(repeated.IsUpToDate);
        Assert.HasCount(0, repeated.AppliedMigrations);
        Assert.AreEqual(3, repeated.TotalAppliedInDatabase);
        Assert.AreEqual(updatedProfile, (await provider.GetRequiredService<IProfileRepository>().ListProfilesAsync().ConfigureAwait(false)).Single());
        Assert.AreEqual(skill with { Enabled = false }, (await provider.GetRequiredService<ISkillPathRepository>().ListSkillPathsAsync().ConfigureAwait(false)).Single());
        SkillService service = new(provider.GetRequiredService<ISkillPathRepository>(), new SkillDirectoryScanner(provider.GetRequiredService<ISkillPathRepository>(), provider.GetRequiredService<IAppSettingsStore>()));
        Assert.IsFalse(await service.DeletePathAsync(skill.Id, CancellationToken.None).ConfigureAwait(false));
        Assert.IsTrue(await provider.GetRequiredService<ISkillPathRepository>().DeleteSkillPathAsync(skill.Id).ConfigureAwait(false));
    }

    [TestMethod]
    public async Task FolderlessChat_SqliteMigrationPreservesDataAndRejectsLossyDowngradeAsync()
    {
        // Arrange
        string path = Path.Combine(this._directory, "initial-migration.db");
        DbContextOptions<SqliteContext> options = new DbContextOptionsBuilder<SqliteContext>().UseSqlite($"Data Source={path}").Options;
        await using SqliteContext context = new(options);
        string initialMigration = context.Database.GetMigrations().First();
        await context.GetService<IMigrator>().MigrateAsync(initialMigration).ConfigureAwait(false);
        ServiceCollection services = new();
        services.AddPeonyAISqliteStorage(path);
        using ServiceProvider provider = services.BuildServiceProvider();
        ModelProviderConfig modelProvider = new("provider", "Provider", ModelApiFormat.OpenAIResponses, "https://example.com", "model", true, DateTimeOffset.UtcNow)
        {
            EndpointType = ModelEndpointType.OpenAI,
            AuthenticationMethod = ModelAuthenticationMethod.ApiKey,
            SubscriptionId = "subscription",
        };
        modelProvider = await provider.GetRequiredService<IModelProviderRepository>().UpsertModelProviderAsync(modelProvider).ConfigureAwait(false);
        FolderInfo folder = await provider.GetRequiredService<IFolderRepository>().UpsertFolderAsync(this._directory, "Workspace").ConfigureAwait(false);
        DateTimeOffset created = DateTimeOffset.UtcNow;
        TaskRecord task = new(Guid.CreateVersion7(), folder.Id, "Task", "peony", AgentExecutionMode.PlanOnly, "queued", null, created, created);
        await context.Database.ExecuteSqlAsync($"""
            INSERT INTO tasks (id, folder_id, title, agent_id, execution_mode, status, created_at, updated_at)
            VALUES ({task.Id.ToString("D")}, {folder.Id.ToString("D")}, {task.Title}, {task.AgentId}, {task.ExecutionMode.ToString()}, {task.Status}, {created}, {created})
            """).ConfigureAwait(false);
        TaskEventRecord taskEvent = await provider.GetRequiredService<ITaskEventStore>().AppendTaskEventAsync(task.Id, "Created", "{\"message\":\"preserved\"}").ConfigureAwait(false);
        FileChangeRecord change = new(Guid.CreateVersion7(), task.Id, "report.md", FileChangeType.Modified, null, "plain text diff", false, DateTimeOffset.UtcNow);
        await provider.GetRequiredService<IFileChangeRepository>().RecordFileChangeAsync(change).ConfigureAwait(false);

        // Act
        DatabaseMigrationResult result = await provider.GetRequiredService<DatabaseMigrator>().MigrateAsync().ConfigureAwait(false);

        // Assert
        Assert.HasCount(2, result.AppliedMigrations);
        Assert.AreEqual(3, result.TotalAppliedInDatabase);
        Assert.AreEqual(modelProvider, (await provider.GetRequiredService<IModelProviderRepository>().ListModelProvidersAsync().ConfigureAwait(false)).Single());
        Assert.AreEqual(folder, await provider.GetRequiredService<IFolderRepository>().GetFolderAsync(folder.Id).ConfigureAwait(false));
        Assert.AreEqual(task, await provider.GetRequiredService<ITaskRepository>().GetTaskAsync(task.Id).ConfigureAwait(false));
        Assert.AreEqual(taskEvent, (await provider.GetRequiredService<ITaskEventStore>().ListTaskEventsAsync(task.Id).ConfigureAwait(false)).Single());
        Assert.AreEqual(change, (await provider.GetRequiredService<IFileChangeRepository>().ListFileChangesAsync(task.Id).ConfigureAwait(false)).Single());

        Assert.AreEqual("OpenAIResponses", await context.Database.SqlQuery<string>($"SELECT api_format AS Value FROM model_providers WHERE id = 'provider'").SingleAsync().ConfigureAwait(false));
        Assert.AreEqual("OpenAI", await context.Database.SqlQuery<string>($"SELECT endpoint_type AS Value FROM model_providers WHERE id = 'provider'").SingleAsync().ConfigureAwait(false));
        Assert.AreEqual("ApiKey", await context.Database.SqlQuery<string>($"SELECT authentication_method AS Value FROM model_providers WHERE id = 'provider'").SingleAsync().ConfigureAwait(false));

        IMigrator schema = context.GetService<IMigrator>();
        await schema.MigrateAsync(initialMigration).ConfigureAwait(false);
        Assert.HasCount(1, (await context.Database.GetAppliedMigrationsAsync().ConfigureAwait(false)).ToArray());
        await schema.MigrateAsync().ConfigureAwait(false);

        ITaskRepository tasks = provider.GetRequiredService<ITaskRepository>();
        ITaskEventStore events = provider.GetRequiredService<ITaskEventStore>();
        TaskRecord chat = await tasks.CreateTaskAsync(null, "Chat", "peony", AgentExecutionMode.PlanOnly, "completed").ConfigureAwait(false);
        TaskEventRecord chatEvent = await events.AppendTaskEventAsync(chat.Id, "Created", "{}").ConfigureAwait(false);
        Assert.IsTrue(await tasks.SetTaskPinnedAsync(chat.Id, true).ConfigureAwait(false));
        string folderlessMigration = context.Database.GetMigrations().Skip(1).First();
        await schema.MigrateAsync(folderlessMigration).ConfigureAwait(false);
        Microsoft.Data.Sqlite.SqliteException failure = await Assert.ThrowsAsync<Microsoft.Data.Sqlite.SqliteException>(
            () => schema.MigrateAsync(initialMigration)).ConfigureAwait(false);
        StringAssert.Contains(failure.Message, "no_folderless_tasks");
        Assert.HasCount(2, (await context.Database.GetAppliedMigrationsAsync().ConfigureAwait(false)).ToArray());
        await schema.MigrateAsync().ConfigureAwait(false);
        Assert.AreEqual(chat, await tasks.GetTaskAsync(chat.Id).ConfigureAwait(false));
        Assert.AreEqual(chatEvent, (await events.ListTaskEventsAsync(chat.Id).ConfigureAwait(false)).Single());
        Assert.AreEqual(taskEvent, (await events.ListTaskEventsAsync(task.Id).ConfigureAwait(false)).Single());
        await Assert.ThrowsAsync<DbUpdateException>(() => tasks.CreateTaskAsync(Guid.NewGuid(), "Invalid", "peony", AgentExecutionMode.PlanOnly, "queued")).ConfigureAwait(false);
        Assert.IsTrue(await provider.GetRequiredService<IFolderRepository>().DeleteFolderAsync(folder.Id).ConfigureAwait(false));
        Assert.IsNull(await tasks.GetTaskAsync(task.Id).ConfigureAwait(false));
        Assert.AreEqual(chat, await tasks.GetTaskAsync(chat.Id).ConfigureAwait(false));
    }

    [TestMethod]
    [DataRow(false)]
    [DataRow(true)]
    public async Task ContributorSeeding_PreservesUserDataAndFillsEmptyTablesAfterMigrationOnlyAsync(bool asynchronous)
    {
        // Arrange
        string directory = Path.Combine(this._directory, $"seeding-{asynchronous}");
        Directory.CreateDirectory(directory);
        string path = Path.Combine(directory, "peonyai.db");
        DbContextOptions<SqliteContext> options = new DbContextOptionsBuilder<SqliteContext>().UseSqlite($"Data Source={path}").Options;
        ServiceCollection services = new();
        services.AddPeonyAISqliteStorage(path);
        using ServiceProvider provider = services.BuildServiceProvider();
        async Task MigrateAsync()
        {
            await using SqliteContext context = new(options);
            if (asynchronous)
            {
                await context.Database.MigrateAsync().ConfigureAwait(false);
            }
            else
            {
                context.Database.Migrate();
            }
        }

        // Act
        await MigrateAsync().ConfigureAwait(false);
        Assert.HasCount(0, await provider.GetRequiredService<IProfileRepository>().ListProfilesAsync().ConfigureAwait(false));
        Assert.HasCount(0, await provider.GetRequiredService<ISkillPathRepository>().ListSkillPathsAsync().ConfigureAwait(false));
        Assert.HasCount(0, await provider.GetRequiredService<IUserDefinedAgentRepository>().ListUserDefinedAgentsAsync().ConfigureAwait(false));
        await InitializeDatabaseAsync(directory).ConfigureAwait(false);
        UserProfile originalProfile = (await provider.GetRequiredService<IProfileRepository>().ListProfilesAsync().ConfigureAwait(false)).Single();
        SkillPathRecord originalSkill = (await provider.GetRequiredService<ISkillPathRepository>().ListSkillPathsAsync().ConfigureAwait(false)).Single();
        await using (SqliteContext context = new(options))
        {
            await context.Database.ExecuteSqlRawAsync("DELETE FROM profiles; DELETE FROM skill_paths;").ConfigureAwait(false);
        }

        UserProfile customProfile = await provider.GetRequiredService<IProfileRepository>().UpsertProfileAsync(originalProfile with { Id = "custom-profile", Name = "Custom" }).ConfigureAwait(false);
        SkillPathRecord customSkill = await provider.GetRequiredService<ISkillPathRepository>().AddSkillPathAsync(this._directory, true).ConfigureAwait(false);
        await provider.GetRequiredService<ISkillPathRepository>().SetSkillPathEnabledAsync(customSkill.Id, false).ConfigureAwait(false);
        await MigrateAsync().ConfigureAwait(false);
        await InitializeDatabaseAsync(directory).ConfigureAwait(false);

        // Assert
        Assert.AreEqual("default-profile", originalProfile.Id);
        Assert.AreEqual("个人用户", originalProfile.Role);
        Assert.AreEqual("concise", originalProfile.Tone);
        Assert.AreEqual("default-skills", originalSkill.Id);
        Assert.AreEqual(Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.UserProfile), ".peonyai", "skills"), originalSkill.Path);
        Assert.IsTrue(originalSkill.BuiltIn);
        Assert.AreEqual(customProfile, (await provider.GetRequiredService<IProfileRepository>().ListProfilesAsync().ConfigureAwait(false)).Single());
        Assert.AreEqual(customSkill with { Enabled = false }, (await provider.GetRequiredService<ISkillPathRepository>().ListSkillPathsAsync().ConfigureAwait(false)).Single());

        // Act
        await using (SqliteContext context = new(options))
        {
            await context.Database.ExecuteSqlRawAsync("DELETE FROM profiles; DELETE FROM skill_paths;").ConfigureAwait(false);
        }

        await MigrateAsync().ConfigureAwait(false);
        await MigrateAsync().ConfigureAwait(false);
        Assert.HasCount(0, await provider.GetRequiredService<IProfileRepository>().ListProfilesAsync().ConfigureAwait(false));
        Assert.HasCount(0, await provider.GetRequiredService<ISkillPathRepository>().ListSkillPathsAsync().ConfigureAwait(false));
        await InitializeDatabaseAsync(directory).ConfigureAwait(false);
        await InitializeDatabaseAsync(directory).ConfigureAwait(false);

        // Assert
        Assert.AreEqual("default-profile", (await provider.GetRequiredService<IProfileRepository>().ListProfilesAsync().ConfigureAwait(false)).Single().Id);
        Assert.AreEqual("default-skills", (await provider.GetRequiredService<ISkillPathRepository>().ListSkillPathsAsync().ConfigureAwait(false)).Single().Id);
        await using SqliteContext finalContext = new(options);
        Assert.HasCount(3, (await finalContext.Database.GetAppliedMigrationsAsync().ConfigureAwait(false)).ToArray());
    }

    [TestMethod]
    public async Task InitializeAsync_RejectsUnmanagedTablesWithoutChangingDataAsync()
    {
        // Arrange
        string path = Path.Combine(this._directory, "unmanaged.db");
        await using SqliteConnection connection = new(new SqliteConnectionStringBuilder { DataSource = path }.ToString());
        await connection.OpenAsync().ConfigureAwait(false);
        await using SqliteCommand command = connection.CreateCommand();
        command.CommandText = "CREATE TABLE profiles (id TEXT PRIMARY KEY, name TEXT); INSERT INTO profiles VALUES ('existing', 'Preserved');";
        await command.ExecuteNonQueryAsync().ConfigureAwait(false);
        ServiceCollection services = new();
        services.AddPeonyAISqliteStorage(path);
        using ServiceProvider provider = services.BuildServiceProvider();

        // Act
        await Assert.ThrowsAsync<InvalidOperationException>(() => provider.GetRequiredService<DatabaseMigrator>().MigrateAsync()).ConfigureAwait(false);

        // Assert
        command.CommandText = "SELECT name FROM profiles WHERE id = 'existing';";
        Assert.AreEqual("Preserved", await command.ExecuteScalarAsync().ConfigureAwait(false));
        command.CommandText = "SELECT COUNT(*) FROM sqlite_master WHERE name = '__EFMigrationsHistory';";
        Assert.AreEqual(0L, await command.ExecuteScalarAsync().ConfigureAwait(false));
    }

    [TestMethod]
    public async Task MigrateAsync_RejectsMissingMigrationsBeforeCreatingDatabaseAsync()
    {
        // Arrange
        string path = Path.Combine(this._directory, "missing.db");
        DbContextOptions<UnmigratedContext> options = new DbContextOptionsBuilder<UnmigratedContext>().UseSqlite($"Data Source={path}").Options;
        DatabaseMigrator migrator = new(new DelegateDbContextFactory(() => new UnmigratedContext(options)));

        // Act
        await Assert.ThrowsAsync<InvalidOperationException>(() => migrator.MigrateAsync()).ConfigureAwait(false);

        // Assert
        Assert.IsFalse(File.Exists(path));
    }

    [TestMethod]
    [DataRow("Sqlite", "TEXT")]
    [DataRow("SqlServer", "json")]
    [DataRow("PostgreSql", "jsonb")]
    public void ProviderModel_MapsAnnotatedEntitiesAndNativeTypes(string provider, string jsonType)
    {
        // Arrange
        using PeonyAIDbContext context = provider switch
        {
            "Sqlite" => new SqliteContext(new DbContextOptionsBuilder<SqliteContext>().UseSqlite("Data Source=:memory:").Options),
            "SqlServer" => new SqlServerWorkspaceContext(new DbContextOptionsBuilder<SqlServerWorkspaceContext>().UseSqlServer("Server=localhost;Database=PeonyAIDesign;Integrated Security=True").Options),
            "PostgreSql" => new PostgreSqlWorkspaceContext(new DbContextOptionsBuilder<PostgreSqlWorkspaceContext>().UseNpgsql("Host=localhost;Database=peonyai_design").Options),
            _ => throw new ArgumentOutOfRangeException(nameof(provider)),
        };

        // Act
        IModel model = context.GetService<IDesignTimeModel>().Model;
        IEntityType[] entities = model.GetEntityTypes().ToArray();
        string script = context.Database.GenerateCreateScript();

        // Assert
        Assert.HasCount(13, entities);
        CollectionAssert.AreEquivalent(new[]
        {
            "profiles", "model_providers", "custom_agents", "folders", "skill_paths", "tasks", "task_events",
            "file_changes", "approvals", "mcp_servers", "schedules", "schedule_runs", "app_settings",
        }, entities.Select(entity => entity.GetTableName()).ToArray());
        Assert.IsFalse(string.IsNullOrWhiteSpace(script));
        Assert.IsFalse(context.Database.HasPendingModelChanges(), "The EF model must match existing migrations.");
        string[] migrations = context.Database.GetMigrations().ToArray();
        Assert.HasCount(3, migrations);
        StringAssert.EndsWith(migrations[1], "_AllowFolderlessChat");
        StringAssert.EndsWith(migrations[2], "_AddTaskPinOrder");
        IEntityType tasks = entities.Single(entity => entity.GetTableName() == "tasks");
        IProperty pinOrder = tasks.GetProperties().Single(property => property.GetColumnName() == "pin_order");
        Assert.IsTrue(pinOrder.IsNullable);
        IForeignKey taskFolder = tasks.GetForeignKeys().Single();
        Assert.IsTrue(taskFolder.Properties.Single().IsNullable);
        Assert.AreEqual(DeleteBehavior.Cascade, taskFolder.DeleteBehavior);
        IEntityType modelProvider = entities.Single(entity => entity.GetTableName() == "model_providers");
        foreach ((string propertyName, string columnName) in new[]
        {
            ("ApiFormat", "api_format"), ("EndpointType", "endpoint_type"), ("AuthenticationMethod", "authentication_method"),
        })
        {
            IProperty property = modelProvider.FindProperty(propertyName)!;
            Assert.IsNotNull(property);
            Assert.AreEqual(columnName, property.GetColumnName());
            Assert.AreEqual(typeof(string), property.GetProviderClrType());
        }
        foreach (IEntityType entity in entities)
        {
            Assert.AreEqual("PeonyAI.Persistence.EntityFrameworkCore", entity.ClrType.Namespace);
            Assert.IsTrue(entity.ClrType.Name.EndsWith("Entity", StringComparison.Ordinal));
            Assert.IsNotNull(entity.GetComment());
            Assert.IsNotNull(entity.FindPrimaryKey());
        }

        IEntityType events = entities.Single(entity => entity.GetTableName() == "task_events");
        Assert.AreEqual(ValueGenerated.OnAdd, events.FindProperty("Seq")!.ValueGenerated);
        Assert.IsTrue(events.GetIndexes().Any(index => index.Properties.Select(property => property.Name).SequenceEqual(new[] { "TaskId", "Seq" })));
        Assert.AreEqual(DeleteBehavior.Cascade, events.GetForeignKeys().Single().DeleteBehavior);
        Assert.AreEqual(jsonType, events.FindProperty("Payload")!.GetColumnType());
        Assert.IsFalse(events.FindProperty("Payload")!.IsNullable);
        Assert.AreEqual(jsonType, entities.Single(entity => entity.GetTableName() == "custom_agents").FindProperty("SkillIds")!.GetColumnType());
        Assert.AreEqual(jsonType, entities.Single(entity => entity.GetTableName() == "app_settings").FindProperty("Value")!.GetColumnType());
        foreach (string table in new[] { "folders", "skill_paths" })
        {
            Assert.IsTrue(entities.Single(entity => entity.GetTableName() == table).GetIndexes()
                .Any(index => index.IsUnique && index.Properties.Single().Name == "Path"));
        }
    }

    [TestMethod]
    [DataRow("\"dark\"")]
    [DataRow("42")]
    [DataRow("true")]
    [DataRow("null")]
    [DataRow("[1,2]")]
    [DataRow("  { \"nested\" : null }  ")]
    public void SqlServerSettings_PreserveJsonTextInsideNativeJson(string value)
    {
        // Arrange
        using SqlServerWorkspaceContext context = new(new DbContextOptionsBuilder<SqlServerWorkspaceContext>()
            .UseSqlServer("Server=localhost;Database=peonyai_design;Integrated Security=True").Options);
        IProperty property = context.Model.GetEntityTypes().Single(entity => entity.GetTableName() == "app_settings").FindProperty("Value")!;
        Microsoft.EntityFrameworkCore.Storage.ValueConversion.ValueConverter converter = property.GetValueConverter()!;

        // Act
        string stored = (string)converter.ConvertToProvider(value)!;
        using JsonDocument document = JsonDocument.Parse(stored);
        string restored = (string)converter.ConvertFromProvider(stored)!;

        // Assert
        Assert.AreEqual("json", property.GetColumnType());
        Assert.AreEqual(JsonValueKind.Array, document.RootElement.ValueKind);
        Assert.AreEqual(value, restored);
    }

    [TestMethod]
    public async Task ProfilesSkillsAndSettings_UpsertWithoutDuplicatesAsync()
    {
        // Arrange
        DateTimeOffset now = DateTimeOffset.UtcNow;
        UserProfile first = new("first", "First", "Personal", "concise", string.Empty, true, now);
        UserProfile second = first with { Id = "second", Name = "Second" };
        using WorkspaceService service = new(this._provider.GetRequiredService<IProfileRepository>(), this._provider.GetRequiredService<IFolderRepository>(), this._provider.GetRequiredService<IAppSettingsStore>());

        // Act
        await service.UpdateProfileAsync(first.Id, first, CancellationToken.None).ConfigureAwait(false);
        await service.UpdateProfileAsync(second.Id, second, CancellationToken.None).ConfigureAwait(false);
        await service.UpdateProfileAsync(first.Id, first with { Name = "Updated" }, CancellationToken.None).ConfigureAwait(false);
        SkillService skills = new(this._provider.GetRequiredService<ISkillPathRepository>(), new SkillDirectoryScanner(this._provider.GetRequiredService<ISkillPathRepository>(), this._provider.GetRequiredService<IAppSettingsStore>()));
        SkillPathRecord skill = await skills.AddPathAsync($" {this._directory} ", CancellationToken.None).ConfigureAwait(false);
        Assert.IsTrue(await this._provider.GetRequiredService<ISkillPathRepository>().SetSkillPathEnabledAsync(skill.Id, false).ConfigureAwait(false));
        SkillPathRecord repeated = await skills.AddPathAsync(this._directory, CancellationToken.None).ConfigureAwait(false);
        await this._provider.GetRequiredService<IAppSettingsStore>().SetSettingAsync("theme", "\"light\"").ConfigureAwait(false);
        await this._provider.GetRequiredService<IAppSettingsStore>().SetSettingAsync("theme", "\"dark\"").ConfigureAwait(false);

        // Assert
        IReadOnlyList<UserProfile> profiles = await this._provider.GetRequiredService<IProfileRepository>().ListProfilesAsync().ConfigureAwait(false);
        Assert.AreEqual(3, profiles.Count);
        Assert.AreEqual("first", profiles.Single(profile => profile.IsActive).Id);
        Assert.AreEqual("Updated", profiles.Single(profile => profile.Id == "first").Name);
        Assert.AreEqual(skill.Id, repeated.Id);
        Assert.IsTrue(repeated.Enabled);
        Assert.HasCount(2, await this._provider.GetRequiredService<ISkillPathRepository>().ListSkillPathsAsync().ConfigureAwait(false));
        Assert.AreEqual("\"dark\"", await this._provider.GetRequiredService<IAppSettingsStore>().GetSettingAsync("theme").ConfigureAwait(false));
        Assert.IsNull(await this._provider.GetRequiredService<IAppSettingsStore>().GetSettingAsync("missing").ConfigureAwait(false));
        Assert.IsTrue(await this._provider.GetRequiredService<ISkillPathRepository>().DeleteSkillPathAsync(skill.Id).ConfigureAwait(false));
        Assert.IsFalse(await this._provider.GetRequiredService<ISkillPathRepository>().DeleteSkillPathAsync(skill.Id).ConfigureAwait(false));
        Assert.HasCount(1, await this._provider.GetRequiredService<ISkillPathRepository>().ListSkillPathsAsync().ConfigureAwait(false));
    }

    [TestMethod]
    public async Task TasksEventsAndChanges_PersistUpdatesAndCascadeDeleteAsync()
    {
        // Arrange
        FolderInfo folder = await this._provider.GetRequiredService<IFolderRepository>().UpsertFolderAsync(this._directory, "Original").ConfigureAwait(false);
        FolderInfo updated = await this._provider.GetRequiredService<IFolderRepository>().UpsertFolderAsync(this._directory, "Updated").ConfigureAwait(false);
        TaskRecord task = await this._provider.GetRequiredService<ITaskRepository>().CreateTaskAsync(folder.Id, " Task ", "peony", AgentExecutionMode.PlanOnly, "queued").ConfigureAwait(false);
        Assert.AreEqual("queued", task.Status);
        FileChangeRecord change = new(Guid.CreateVersion7(), task.Id, "report.md", FileChangeType.Modified, null, "plain text diff", false, DateTimeOffset.UtcNow);

        // Act
        TaskEventRecord first = await this._provider.GetRequiredService<ITaskEventStore>().AppendTaskEventAsync(task.Id, "First", "{}").ConfigureAwait(false);
        TaskEventRecord second = await this._provider.GetRequiredService<ITaskEventStore>().AppendTaskEventAsync(task.Id, "Second", "{}").ConfigureAwait(false);
        await this._provider.GetRequiredService<ITaskRepository>().UpdateTaskStateAsync(task.Id, "completed", "external").ConfigureAwait(false);
        await this._provider.GetRequiredService<ITaskRepository>().UpdateTaskStateAsync(task.Id, "completed").ConfigureAwait(false);
        await this._provider.GetRequiredService<IFileChangeRepository>().RecordFileChangeAsync(change).ConfigureAwait(false);
        Assert.IsTrue(await this._provider.GetRequiredService<IFileChangeRepository>().MarkFileChangeRestoredAsync(change.Id).ConfigureAwait(false));

        // Assert
        Assert.AreEqual(folder.Id, updated.Id);
        Assert.AreEqual(folder.CreatedAt, updated.CreatedAt);
        Assert.AreEqual("Updated", (await this._provider.GetRequiredService<IFolderRepository>().GetFolderAsync(folder.Id).ConfigureAwait(false))?.Name);
        TaskRecord? loaded = await this._provider.GetRequiredService<ITaskRepository>().GetTaskAsync(task.Id).ConfigureAwait(false);
        Assert.IsNotNull(loaded);
        Assert.AreEqual(" Task ", loaded.Title);
        Assert.AreEqual("completed", loaded.Status);
        Assert.AreEqual("external", loaded.ExternalSessionId);
        Assert.IsTrue(second.Seq > first.Seq);
        IReadOnlyList<TaskEventRecord> events = await this._provider.GetRequiredService<ITaskEventStore>().ListTaskEventsAsync(task.Id, first.Seq).ConfigureAwait(false);
        Assert.HasCount(1, events);
        Assert.AreEqual(second.Seq, events[0].Seq);
        FileChangeRecord storedChange = (await this._provider.GetRequiredService<IFileChangeRepository>().ListFileChangesAsync(task.Id).ConfigureAwait(false)).Single();
        Assert.IsTrue(storedChange.Restored);
        Assert.AreEqual(change.DiffPreview, storedChange.DiffPreview);
        Assert.IsTrue(await this._provider.GetRequiredService<IFolderRepository>().DeleteFolderAsync(folder.Id).ConfigureAwait(false));
        Assert.IsNull(await this._provider.GetRequiredService<ITaskRepository>().GetTaskAsync(task.Id).ConfigureAwait(false));
        Assert.HasCount(0, await this._provider.GetRequiredService<ITaskRepository>().ListTasksAsync().ConfigureAwait(false));
        Assert.HasCount(0, await this._provider.GetRequiredService<IFolderRepository>().ListFoldersAsync().ConfigureAwait(false));
        Assert.HasCount(0, await this._provider.GetRequiredService<ITaskEventStore>().ListTaskEventsAsync(task.Id).ConfigureAwait(false));
        Assert.HasCount(0, await this._provider.GetRequiredService<IFileChangeRepository>().ListFileChangesAsync(task.Id).ConfigureAwait(false));
    }

    [TestMethod]
    public async Task RepositoryInputs_PreserveValuesWithoutBusinessRulesAsync()
    {
        // Arrange
        UserProfile original = (await this._provider.GetRequiredService<IProfileRepository>().ListProfilesAsync().ConfigureAwait(false)).Single();
        UserProfile another = original with { Id = "another" };

        // Act
        await this._provider.GetRequiredService<IProfileRepository>().UpsertProfileAsync(another).ConfigureAwait(false);
        FolderInfo folder = await this._provider.GetRequiredService<IFolderRepository>().UpsertFolderAsync("relative-directory", " Raw ").ConfigureAwait(false);
        SkillPathRecord skill = await this._provider.GetRequiredService<ISkillPathRepository>().AddSkillPathAsync(" skill-path ", false).ConfigureAwait(false);
        await this._provider.GetRequiredService<IAppSettingsStore>().SetSettingAsync(string.Empty, "{}").ConfigureAwait(false);
        using WorkspaceService service = new(this._provider.GetRequiredService<IProfileRepository>(), this._provider.GetRequiredService<IFolderRepository>(), this._provider.GetRequiredService<IAppSettingsStore>());
        await service.CreateFolderAsync(this._directory, " Display ", CancellationToken.None).ConfigureAwait(false);

        // Assert
        Assert.AreEqual(2, (await this._provider.GetRequiredService<IProfileRepository>().ListProfilesAsync().ConfigureAwait(false)).Count(profile => profile.IsActive));
        Assert.AreEqual("relative-directory", folder.Path);
        Assert.AreEqual(" Raw ", folder.Name);
        Assert.AreEqual(" skill-path ", skill.Path);
        Assert.IsFalse(skill.Enabled);
        Assert.AreEqual("{}", await this._provider.GetRequiredService<IAppSettingsStore>().GetSettingAsync(string.Empty).ConfigureAwait(false));
        Assert.AreEqual("Display", (await this._provider.GetRequiredService<IFolderRepository>().ListFoldersAsync().ConfigureAwait(false)).Single(item => item.Path == this._directory).Name);
    }

    [TestMethod]
    public async Task UpdateProfileAsync_RollsBackBatchWhenInsertFailsAsync()
    {
        // Arrange
        UserProfile original = (await this._provider.GetRequiredService<IProfileRepository>().ListProfilesAsync().ConfigureAwait(false)).Single();
        using WorkspaceService service = new(this._provider.GetRequiredService<IProfileRepository>(), this._provider.GetRequiredService<IFolderRepository>(), this._provider.GetRequiredService<IAppSettingsStore>());
        await using (SqliteConnection connection = new(new SqliteConnectionStringBuilder { DataSource = this._databasePath }.ToString()))
        {
            await connection.OpenAsync().ConfigureAwait(false);
            await using SqliteCommand command = connection.CreateCommand();
            command.CommandText = "CREATE TRIGGER reject_profile BEFORE INSERT ON profiles WHEN NEW.id = 'rejected' BEGIN SELECT RAISE(ABORT, 'test insert failure'); END;";
            await command.ExecuteNonQueryAsync().ConfigureAwait(false);
        }

        // Act
        await Assert.ThrowsAsync<DbUpdateException>(() => service.UpdateProfileAsync("rejected", original, CancellationToken.None)).ConfigureAwait(false);

        // Assert
        Assert.AreEqual(original, (await this._provider.GetRequiredService<IProfileRepository>().ListProfilesAsync().ConfigureAwait(false)).Single());
    }

    [TestMethod]
    public async Task UpdateProfileAsync_ConcurrentUpdatesKeepOneActiveProfileAsync()
    {
        // Arrange
        UserProfile original = (await this._provider.GetRequiredService<IProfileRepository>().ListProfilesAsync().ConfigureAwait(false)).Single();
        using WorkspaceService service = new(this._provider.GetRequiredService<IProfileRepository>(), this._provider.GetRequiredService<IFolderRepository>(), this._provider.GetRequiredService<IAppSettingsStore>());

        // Act
        await Task.WhenAll(Enumerable.Range(0, 8).Select(index => Task.Run(() => service.UpdateProfileAsync($"profile-{index}", original, CancellationToken.None)))).ConfigureAwait(false);

        // Assert
        IReadOnlyList<UserProfile> profiles = await this._provider.GetRequiredService<IProfileRepository>().ListProfilesAsync().ConfigureAwait(false);
        Assert.HasCount(9, profiles);
        Assert.AreEqual(1, profiles.Count(profile => profile.IsActive));
    }

    [TestMethod]
    public async Task RecordScheduleRunAsync_RollsBackSummaryWhenRunInsertFailsAsync()
    {
        // Arrange
        FolderInfo folder = await this._provider.GetRequiredService<IFolderRepository>().UpsertFolderAsync(this._directory, "Workspace").ConfigureAwait(false);
        ScheduleDefinition schedule = new("schedule", "Schedule", new(ScheduleTriggerKind.Daily, new TimeOnly(12, 0)), "peony", folder.Id, "Prompt", true, "Previous", DateTimeOffset.UtcNow);
        schedule = await this._provider.GetRequiredService<IScheduleRepository>().UpsertScheduleAsync(schedule).ConfigureAwait(false);
        await using (SqliteConnection connection = new(new SqliteConnectionStringBuilder { DataSource = this._databasePath }.ToString()))
        {
            await connection.OpenAsync().ConfigureAwait(false);
            await using SqliteCommand command = connection.CreateCommand();
            command.CommandText = "CREATE TRIGGER reject_run BEFORE INSERT ON schedule_runs BEGIN SELECT RAISE(ABORT, 'test insert failure'); END;";
            await command.ExecuteNonQueryAsync().ConfigureAwait(false);
        }

        // Act
        ScheduleRunRecord run = new("run", schedule.Id, "success", "Replacement", DateTimeOffset.UtcNow);
        await Assert.ThrowsAsync<DbUpdateException>(() => this._provider.GetRequiredService<IScheduleRepository>().RecordScheduleRunAsync(run, "Replacement", run.ExecutedAt)).ConfigureAwait(false);

        // Assert
        ScheduleDefinition loaded = (await this._provider.GetRequiredService<IScheduleRepository>().ListSchedulesAsync().ConfigureAwait(false)).Single();
        Assert.AreEqual("Previous", loaded.LastRunSummary);
        Assert.AreEqual(schedule.UpdatedAt, loaded.UpdatedAt);
        Assert.HasCount(0, await this._provider.GetRequiredService<IScheduleRepository>().ListScheduleRunsAsync().ConfigureAwait(false));
    }

    [TestMethod]
    [DataRow(ModelApiFormat.OpenAIChatCompletions, ModelEndpointType.Custom, ModelAuthenticationMethod.None)]
    [DataRow(ModelApiFormat.OpenAIResponses, ModelEndpointType.Azure, ModelAuthenticationMethod.AzureCli)]
    [DataRow(ModelApiFormat.AnthropicMessages, ModelEndpointType.Anthropic, ModelAuthenticationMethod.ApiKey)]
    [DataRow(ModelApiFormat.GeminiGenerateContent, ModelEndpointType.Google, ModelAuthenticationMethod.ApiKey)]
    public async Task ModelProviders_RoundTripCurrentConfigurationAsync(ModelApiFormat apiFormat, ModelEndpointType endpointType, ModelAuthenticationMethod authenticationMethod)
    {
        // Arrange
        IModelProviderRepository repository = this._provider.GetRequiredService<IModelProviderRepository>();
        ModelProviderConfig config = new("provider", "Provider", apiFormat, "https://example.com", "model", true, DateTimeOffset.UtcNow)
        {
            EndpointType = endpointType,
            AuthenticationMethod = authenticationMethod,
            TenantId = "tenant",
            SubscriptionId = "subscription",
            ClientId = "client",
        };

        // Act
        ModelProviderConfig saved = await repository.UpsertModelProviderAsync(config).ConfigureAwait(false);
        ModelProviderConfig loaded = (await repository.ListModelProvidersAsync().ConfigureAwait(false)).Single();
        ModelProviderConfig updated = await repository.UpsertModelProviderAsync(loaded with { Name = "Updated", Enabled = false }).ConfigureAwait(false);

        // Assert
        Assert.AreEqual(config with { UpdatedAt = saved.UpdatedAt }, saved);
        Assert.AreEqual(saved, loaded);
        Assert.AreEqual(saved with { Name = "Updated", Enabled = false, UpdatedAt = updated.UpdatedAt }, updated);
        Assert.AreEqual(updated, (await repository.ListModelProvidersAsync().ConfigureAwait(false)).Single());
    }

    [TestMethod]
    [DataRow("deleted")]
    [DataRow("missing")]
    [DataRow("cancelled")]
    public async Task ModelProviderDelete_ClearsRuntimeCredentialOnlyAfterDeletionAsync(string outcome)
    {
        // Arrange
        const string ProviderId = "provider-delete";
        IModelProviderRepository repository = this._provider.GetRequiredService<IModelProviderRepository>();
        if (outcome != "missing")
        {
            await repository.UpsertModelProviderAsync(new(ProviderId, "Provider", ModelApiFormat.OpenAIChatCompletions,
                "https://example.com", "model", true, DateTimeOffset.UtcNow)).ConfigureAwait(false);
        }

        InMemoryModelSecretStore secrets = new();
        secrets.SetSecret(ProviderId, "fixture-secret");
        ModelProviderService service = new(repository, secrets, new(new(secrets, []), []));
        using CancellationTokenSource cancellation = new();
        if (outcome == "cancelled")
        {
            cancellation.Cancel();
        }

        // Act
        Task<bool> deletion = service.DeleteAsync(ProviderId, cancellation.Token);

        // Assert
        if (outcome == "cancelled")
        {
            await Assert.ThrowsAsync<OperationCanceledException>(() => deletion).ConfigureAwait(false);
        }
        else
        {
            Assert.AreEqual(outcome == "deleted", await deletion.ConfigureAwait(false));
        }

        Assert.AreEqual(outcome != "deleted", secrets.HasSecret(ProviderId));
        IReadOnlyList<ModelProviderConfig> providers = await repository.ListModelProvidersAsync().ConfigureAwait(false);
        Assert.AreEqual(outcome == "cancelled", providers.Any(provider => provider.Id == ProviderId));
    }

    [TestMethod]
    public async Task ProvidersAgentsMcpAndSchedules_RoundTripAndDeleteAsync()
    {
        // Arrange
        DateTimeOffset now = DateTimeOffset.UtcNow;
        FolderInfo folder = await this._provider.GetRequiredService<IFolderRepository>().UpsertFolderAsync(this._directory, "Workspace").ConfigureAwait(false);
        ModelProviderConfig provider = new("provider", "Provider", ModelApiFormat.OpenAIResponses, "https://example.com", "model", true, now)
        {
            EndpointType = ModelEndpointType.Azure,
            AuthenticationMethod = ModelAuthenticationMethod.AzureCli,
            SubscriptionId = "subscription",
        };
        UserDefinedAgent agent = new("agent", "Agent", "Description", "green", provider.Id, "model", "Instructions", ["one", "two"], now);
        McpServerDefinition server = new("mcp", "Server", McpTransportType.Stdio, "command", true, now);
        ScheduleDefinition schedule = new("schedule", "Schedule", new(ScheduleTriggerKind.Weekly, new TimeOnly(12, 0), Weekdays: [DayOfWeek.Monday, DayOfWeek.Friday]),
            agent.Id, folder.Id, "Prompt", true, null, now, " UTC ");

        // Act
        await this._provider.GetRequiredService<IModelProviderRepository>().UpsertModelProviderAsync(provider).ConfigureAwait(false);
        await this._provider.GetRequiredService<IUserDefinedAgentRepository>().UpsertUserDefinedAgentAsync(agent).ConfigureAwait(false);
        await this._provider.GetRequiredService<IUserDefinedAgentRepository>().UpsertUserDefinedAgentAsync(agent with { SkillIds = ["three"] }).ConfigureAwait(false);
        await this._provider.GetRequiredService<IMcpServerRepository>().UpsertMcpServerAsync(server).ConfigureAwait(false);
        await this._provider.GetRequiredService<IMcpServerRepository>().UpsertMcpServerAsync(server with { Name = "Updated", CreatedAt = now.AddDays(1) }).ConfigureAwait(false);
        await this._provider.GetRequiredService<IScheduleRepository>().UpsertScheduleAsync(schedule).ConfigureAwait(false);
        ScheduleRunRecord expectedRun = new("run", schedule.Id, "success", "Summary", now);
        ScheduleRunRecord run = await this._provider.GetRequiredService<IScheduleRepository>().RecordScheduleRunAsync(expectedRun, "Saved summary", now.AddMinutes(1)).ConfigureAwait(false);

        // Assert
        ModelProviderConfig loadedProvider = (await this._provider.GetRequiredService<IModelProviderRepository>().ListModelProvidersAsync().ConfigureAwait(false)).Single();
        Assert.AreEqual(provider.ApiFormat, loadedProvider.ApiFormat);
        Assert.AreEqual(provider.EndpointType, loadedProvider.EndpointType);
        Assert.AreEqual(provider.AuthenticationMethod, loadedProvider.AuthenticationMethod);
        Assert.AreEqual(provider.SubscriptionId, loadedProvider.SubscriptionId);
        CollectionAssert.AreEqual(new[] { "three" }, (await this._provider.GetRequiredService<IUserDefinedAgentRepository>().ListUserDefinedAgentsAsync().ConfigureAwait(false)).Single(item => item.Id == agent.Id).SkillIds.ToArray());
        Assert.AreEqual(now, (await this._provider.GetRequiredService<IMcpServerRepository>().ListMcpServersAsync().ConfigureAwait(false)).Single().CreatedAt);
        ScheduleDefinition loadedSchedule = (await this._provider.GetRequiredService<IScheduleRepository>().ListSchedulesAsync().ConfigureAwait(false)).Single();
        Assert.AreEqual(" UTC ", loadedSchedule.TimeZoneId);
        Assert.AreEqual(schedule.Trigger.Kind, loadedSchedule.Trigger.Kind);
        Assert.AreEqual(schedule.Trigger.Time, loadedSchedule.Trigger.Time);
        CollectionAssert.AreEqual(schedule.Trigger.Weekdays, loadedSchedule.Trigger.Weekdays);
        Assert.AreEqual(expectedRun, run);
        Assert.AreEqual("Saved summary", loadedSchedule.LastRunSummary);
        Assert.AreEqual(now.AddMinutes(1), loadedSchedule.UpdatedAt);
        Assert.HasCount(0, await this._provider.GetRequiredService<IScheduleRepository>().ListScheduleRunsAsync(0).ConfigureAwait(false));
        Assert.AreEqual(run, (await this._provider.GetRequiredService<IScheduleRepository>().ListScheduleRunsAsync(1).ConfigureAwait(false)).Single());
        Assert.IsTrue(await this._provider.GetRequiredService<IScheduleRepository>().DeleteScheduleAsync(schedule.Id).ConfigureAwait(false));
        Assert.HasCount(0, await this._provider.GetRequiredService<IScheduleRepository>().ListScheduleRunsAsync().ConfigureAwait(false));
        Assert.IsTrue(await this._provider.GetRequiredService<IMcpServerRepository>().DeleteMcpServerAsync(server.Id).ConfigureAwait(false));
        Assert.IsTrue(await this._provider.GetRequiredService<IUserDefinedAgentRepository>().DeleteUserDefinedAgentAsync(agent.Id).ConfigureAwait(false));
        Assert.IsTrue(await this._provider.GetRequiredService<IModelProviderRepository>().DeleteModelProviderAsync(provider.Id).ConfigureAwait(false));
        Assert.HasCount(0, await this._provider.GetRequiredService<IMcpServerRepository>().ListMcpServersAsync().ConfigureAwait(false));
        Assert.AreEqual("peony-agent", (await this._provider.GetRequiredService<IUserDefinedAgentRepository>().ListUserDefinedAgentsAsync().ConfigureAwait(false)).Single().Id);
        Assert.HasCount(0, await this._provider.GetRequiredService<IModelProviderRepository>().ListModelProvidersAsync().ConfigureAwait(false));
    }

    [TestMethod]
    public async Task ConfigurationServices_LogSavedAndDeletedConfigurationsWithoutContentsAsync()
    {
        // Arrange
        const string Endpoint = "https://example.test/mcp";
        const string Prompt = "Test schedule prompt";
        using CancellationTokenSource deadline = new(TimeSpan.FromSeconds(10));
        ServiceCollection services = new();
        services.AddPeonyAISqliteStorage(this._databasePath);
        services.AddPeonyAICoreServices(new HostRuntimeEndpoint("http://localhost", null), Path.Combine(this._directory, "checkpoints"));
        McpClientTests.RecordingLogger<McpService> mcpLogger = new();
        McpClientTests.RecordingLogger<ScheduleService> scheduleLogger = new();
        services.AddSingleton<ILogger<McpService>>(mcpLogger);
        services.AddSingleton<ILogger<ScheduleService>>(scheduleLogger);
        await using ServiceProvider provider = services.BuildServiceProvider();
        FolderInfo folder = await provider.GetRequiredService<IFolderRepository>().UpsertFolderAsync(this._directory, "Schedule workspace").ConfigureAwait(false);
        McpService mcp = provider.GetRequiredService<McpService>();
        ScheduleService schedules = provider.GetRequiredService<ScheduleService>();
        DateTimeOffset now = DateTimeOffset.UtcNow;

        // Act
        McpServerDefinition server = await mcp.SaveAsync(new("", "Test MCP", McpTransportType.Http, Endpoint, false, now), deadline.Token).ConfigureAwait(false);
        ScheduleDefinition schedule = await schedules.SaveAsync(new("", "Test schedule", new(ScheduleTriggerKind.Daily, new TimeOnly(12, 0)),
            "peony-agent", folder.Id, Prompt, false, null, now, "UTC"), deadline.Token).ConfigureAwait(false);
        bool serverDeleted = await mcp.DeleteAsync(server.Id, deadline.Token).ConfigureAwait(false);
        bool scheduleDeleted = await schedules.DeleteAsync(schedule.Id, deadline.Token).ConfigureAwait(false);
        bool missingServerDeleted = await mcp.DeleteAsync(server.Id, deadline.Token).ConfigureAwait(false);
        bool missingScheduleDeleted = await schedules.DeleteAsync(schedule.Id, deadline.Token).ConfigureAwait(false);

        // Assert
        Assert.IsTrue(serverDeleted);
        Assert.IsTrue(scheduleDeleted);
        Assert.IsFalse(missingServerDeleted);
        Assert.IsFalse(missingScheduleDeleted);
        AssertConfigurationLogs(mcpLogger.Entries, server.Id, Endpoint);
        AssertConfigurationLogs(scheduleLogger.Entries, schedule.Id, Prompt);
    }

    private static void AssertConfigurationLogs((LogLevel Level, string Message, Exception? Exception)[] entries, string id, string privateContent)
    {
        Assert.HasCount(2, entries);
        StringAssert.Contains(entries[0].Message, "saved");
        StringAssert.Contains(entries[1].Message, "deleted");
        foreach ((LogLevel level, string message, Exception? exception) in entries)
        {
            Assert.AreEqual(LogLevel.Information, level);
            StringAssert.Contains(message, id);
            Assert.DoesNotContain(privateContent, message);
            Assert.IsNull(exception);
        }
    }

    [TestMethod]
    [DataRow(false, "success")]
    [DataRow(true, "success")]
    [DataRow(false, "failed")]
    [DataRow(false, "cancelled")]
    [DataRow(false, "dependency_interrupted")]
    public async Task ScheduleRun_TracksActivityAndPersistsTaskEventsAsync(bool timed, string outcome)
    {
        // Arrange
        using CancellationTokenSource deadline = new(TimeSpan.FromSeconds(10));
        ServiceCollection services = new();
        services.AddPeonyAISqliteStorage(this._databasePath);
        services.AddPeonyAICoreServices(new HostRuntimeEndpoint("http://localhost", null), Path.Combine(this._directory, "checkpoints"));
        bool dependencyInterrupted = outcome == "dependency_interrupted";
        string expectedStatus = dependencyInterrupted ? "failed" : outcome;
        GatedScheduleAgent adapter = new(outcome == "failed", dependencyInterrupted);
        McpClientTests.RecordingLogger<TaskExecutionCoordinator> logger = new();
        services.AddSingleton<ILogger<TaskExecutionCoordinator>>(logger);
        services.AddSingleton<IAgentAdapter>(adapter);
        await using ServiceProvider provider = services.BuildServiceProvider();
        ScheduleService service = provider.GetRequiredService<ScheduleService>();
        IScheduleRepository schedules = provider.GetRequiredService<IScheduleRepository>();
        FolderInfo folder = await provider.GetRequiredService<IFolderRepository>().UpsertFolderAsync(this._directory, "Schedule workspace").ConfigureAwait(false);
        DateTimeOffset due = new(2026, 12, 20, 12, 0, 0, TimeSpan.Zero);
        ScheduleDefinition schedule = await service.SaveAsync(new("review", "Review", new(ScheduleTriggerKind.Daily, new TimeOnly(12, 0)),
            adapter.Descriptor.Id, folder.Id, "Create the report", timed, null, due, "UTC"), deadline.Token).ConfigureAwait(false);

        // Act
        Task<ScheduleRunRecord?>? manual = null;
        if (timed)
        {
            using ScheduleRunnerService runner = new(schedules, provider.GetRequiredService<ScheduleExecutor>());
            IReadOnlyList<string> triggered = await runner.TickAsync(due, deadline.Token).ConfigureAwait(false);
            CollectionAssert.AreEqual(new[] { schedule.Id }, triggered.ToArray());
        }
        else
        {
            manual = service.RunAsync(schedule.Id, deadline.Token);
        }

        AgentRunRequest request = await adapter.Started.Task.WaitAsync(deadline.Token).ConfigureAwait(false);
        ScheduleRunRecord active = service.ListActiveRuns().Single();
        if (expectedStatus == "cancelled")
        {
            Assert.IsTrue(provider.GetRequiredService<TaskService>().Cancel(request.TaskId));
        }

        adapter.Finish.TrySetResult();
        if (manual is not null)
        {
            Assert.IsNotNull(await manual.WaitAsync(deadline.Token).ConfigureAwait(false));
        }

        IScheduleRepository reopenedSchedules = this._provider.GetRequiredService<IScheduleRepository>();
        IReadOnlyList<ScheduleRunRecord> history;
        while ((history = await reopenedSchedules.ListScheduleRunsAsync(cancellationToken: deadline.Token).ConfigureAwait(false)).Count == 0
            || service.ListActiveRuns().Count != 0)
        {
            await Task.Delay(TimeSpan.FromMilliseconds(20), deadline.Token).ConfigureAwait(false);
        }

        // Assert
        Assert.AreEqual("running", active.Status);
        Assert.AreEqual(schedule.Id, active.ScheduleId);
        Assert.AreEqual(request.TaskId, active.TaskId);
        Assert.AreEqual(AgentExecutionMode.AutoHandle, request.ExecutionMode);
        Assert.IsFalse(request.CanApproveMcpCalls);
        ScheduleRunRecord completed = history.Single();
        Assert.AreEqual(active.Id, completed.Id);
        Assert.AreEqual(request.TaskId, completed.TaskId);
        Assert.AreEqual(expectedStatus, completed.Status);
        Assert.AreEqual(outcome switch
        {
            "success" => "Full scheduled response",
            "failed" => "Report failed.",
            "dependency_interrupted" => "An agent dependency interrupted the operation.",
            _ => "Task execution was cancelled.",
        }, completed.Summary);
        if (expectedStatus == "failed")
        {
            (LogLevel level, string message, Exception? exception) = logger.Entries.Single();
            Assert.AreEqual(dependencyInterrupted ? LogLevel.Error : LogLevel.Warning, level);
            StringAssert.Contains(message, request.TaskId.ToString());
            Assert.DoesNotContain(completed.Summary, message);
            Assert.IsNull(exception);
        }
        else
        {
            Assert.HasCount(0, logger.Entries);
        }

        IReadOnlyList<TaskEventRecord> events = await this._provider.GetRequiredService<ITaskEventStore>().ListTaskEventsAsync(request.TaskId).ConfigureAwait(false);
        if (dependencyInterrupted)
        {
            string payload = events.Single(item => item.EventType == nameof(RunFailedEvent)).PayloadJson;
            StringAssert.Contains(payload, "dependency_interrupted");
            Assert.DoesNotContain("Test dependency interrupted", payload);
        }

        StringAssert.Contains(events.Single(item => item.EventType == "UserMessageEvent").PayloadJson, schedule.Prompt);
        StringAssert.Contains(events.Single(item => item.EventType == nameof(TextDeltaEvent)).PayloadJson, "Full scheduled response");
        IReadOnlyList<ArtifactInfo>? artifacts = await provider.GetRequiredService<TaskService>().ListArtifactsAsync(request.TaskId, deadline.Token).ConfigureAwait(false);
        Assert.AreEqual("report.md", artifacts?.Single().RelativePath);
        TaskRecord? task = await this._provider.GetRequiredService<ITaskRepository>().GetTaskAsync(request.TaskId).ConfigureAwait(false);
        Assert.AreEqual(expectedStatus == "success" ? "completed" : expectedStatus, task?.Status);
    }

    [TestMethod]
    public async Task ScheduleRunner_LogsBackgroundFailureWhenHistoryCannotBeSavedAsync()
    {
        // Arrange
        using CancellationTokenSource deadline = new(TimeSpan.FromSeconds(10));
        ServiceCollection services = new();
        services.AddPeonyAISqliteStorage(this._databasePath);
        services.AddPeonyAICoreServices(new HostRuntimeEndpoint("http://localhost", null), Path.Combine(this._directory, "checkpoints"));
        GatedScheduleAgent adapter = new(fail: false);
        adapter.Finish.SetResult();
        McpClientTests.RecordingLogger<ScheduleRunnerService> logger = new();
        services.AddSingleton<IAgentAdapter>(adapter);
        services.AddSingleton<ILogger<ScheduleRunnerService>>(logger);
        await using ServiceProvider provider = services.BuildServiceProvider();
        ScheduleRunnerService runner = provider.GetServices<IHostedService>().OfType<ScheduleRunnerService>().Single();
        FolderInfo folder = await provider.GetRequiredService<IFolderRepository>().UpsertFolderAsync(this._directory, "Schedule workspace").ConfigureAwait(false);
        DateTimeOffset due = new(2026, 12, 20, 12, 0, 0, TimeSpan.Zero);
        ScheduleDefinition schedule = await provider.GetRequiredService<ScheduleService>().SaveAsync(
            new("review", "Review", new(ScheduleTriggerKind.Daily, new TimeOnly(12, 0)), adapter.Descriptor.Id, folder.Id,
                "Create the report", true, null, due, "UTC"), deadline.Token).ConfigureAwait(false);
        await using (SqliteConnection connection = new(new SqliteConnectionStringBuilder { DataSource = this._databasePath }.ToString()))
        {
            await connection.OpenAsync(deadline.Token).ConfigureAwait(false);
            await using SqliteCommand command = connection.CreateCommand();
            command.CommandText = "CREATE TRIGGER reject_run BEFORE INSERT ON schedule_runs BEGIN SELECT RAISE(ABORT, 'Test history write failure'); END;";
            await command.ExecuteNonQueryAsync(deadline.Token).ConfigureAwait(false);
        }

        // Act
        IReadOnlyList<string> triggered = await runner.TickAsync(due, deadline.Token).ConfigureAwait(false);
        await logger.FirstEntry.WaitAsync(deadline.Token).ConfigureAwait(false);

        // Assert
        Assert.AreEqual(schedule.Id, triggered.Single());
        (LogLevel level, string message, Exception? exception) = logger.Entries.Single();
        Assert.AreEqual(LogLevel.Error, level);
        StringAssert.Contains(message, schedule.Id);
        StringAssert.Contains(message, nameof(DbUpdateException));
        Assert.DoesNotContain("Test history write failure", message);
        Assert.IsNull(exception);
    }

    [TestMethod]
    [DataRow(false)]
    [DataRow(true)]
    public async Task ExternalConversation_ChangesWorkspaceWithoutReusingOldSessionAsync(bool originalWorkspaceOnly)
    {
        // Arrange
        using CancellationTokenSource deadline = new(TimeSpan.FromSeconds(10));
        ServiceCollection services = new();
        services.AddLogging();
        services.AddPeonyAISqliteStorage(this._databasePath);
        services.AddPeonyAICoreServices(new HostRuntimeEndpoint("http://localhost", null), Path.Combine(this._directory, "checkpoints"));
        WorkspaceConversationAgent adapter = new();
        services.AddSingleton<IAgentAdapter>(adapter);
        await using ServiceProvider provider = services.BuildServiceProvider();
        TaskService service = provider.GetRequiredService<TaskService>();
        IFolderRepository folders = provider.GetRequiredService<IFolderRepository>();
        FolderInfo first = await folders.UpsertFolderAsync(this._directory, "First", deadline.Token).ConfigureAwait(false);
        FolderInfo second = await folders.UpsertFolderAsync(Directory.CreateDirectory(Path.Combine(this._directory, "second")).FullName,
            "Second", deadline.Token).ConfigureAwait(false);

        // Act
        TaskRecord task;
        if (originalWorkspaceOnly)
        {
            task = await provider.GetRequiredService<ITaskRepository>().CreateTaskAsync(first.Id, "First question", adapter.Descriptor.Id,
                AgentExecutionMode.AskBeforeEdit, "running", deadline.Token).ConfigureAwait(false);
            Assert.IsTrue(provider.GetRequiredService<TaskExecutionCoordinator>().StartRun(
                new(task.Id, first.Path, "First question", AgentExecutionMode.AskBeforeEdit, ContextFiles: ["old-attachment.txt"]), adapter, adapter.Descriptor.Id));
        }
        else
        {
            OperationResult<TaskRecord> created = await service.CreateAsync(first.Id, "First question", adapter.Descriptor.Id,
                AgentExecutionMode.AskBeforeEdit, null, null, ["old-attachment.txt"], deadline.Token).ConfigureAwait(false);
            Assert.IsNotNull(created.Value);
            task = created.Value;
        }

        Guid taskId = task.Id;
        AgentRunRequest firstRun = await WaitForReplyAsync(taskId).ConfigureAwait(false);
        Assert.IsNotNull((await service.SendMessageAsync(taskId, "Same folder", null, deadline.Token).ConfigureAwait(false)).Value);
        AgentRunRequest sameRun = await WaitForReplyAsync(taskId).ConfigureAwait(false);
        Assert.IsNotNull((await service.SetWorkspaceAsync(taskId, second.Id, deadline.Token).ConfigureAwait(false)).Value);
        OperationResult<TaskRecord> refusedClear = await service.SetWorkspaceAsync(taskId, null, deadline.Token).ConfigureAwait(false);
        Assert.IsNotNull((await service.SendMessageAsync(taskId, "Second folder", null, deadline.Token).ConfigureAwait(false)).Value);
        AgentRunRequest secondRun = await WaitForReplyAsync(taskId).ConfigureAwait(false);
        Assert.IsNotNull((await service.SendMessageAsync(taskId, "Continue in second", null, deadline.Token).ConfigureAwait(false)).Value);
        AgentRunRequest continued = await WaitForReplyAsync(taskId).ConfigureAwait(false);

        // Assert
        Assert.IsNull(firstRun.ExternalSessionId);
        Assert.AreEqual("session-1", sameRun.ExternalSessionId);
        Assert.AreEqual("Same folder", sameRun.Prompt);
        Assert.AreEqual(PeonyErrors.TaskWorkspaceRequired, refusedClear.Error);
        Assert.AreEqual(second.Path, secondRun.FolderPath);
        Assert.IsNull(secondRun.ExternalSessionId);
        Assert.IsTrue(secondRun.RequiresSingleUseApprovals);
        Assert.IsNull(secondRun.ContextFiles);
        StringAssert.Contains(secondRun.Prompt, "First question");
        StringAssert.Contains(secondRun.Prompt, "Original reply 1");
        StringAssert.Contains(secondRun.Prompt, "Second folder");
        Assert.DoesNotContain("old-attachment.txt", secondRun.Prompt);
        Assert.AreEqual("session-3", continued.ExternalSessionId);
        IReadOnlyList<TaskEventRecord> events = await provider.GetRequiredService<ITaskEventStore>()
            .ListTaskEventsAsync(taskId, cancellationToken: deadline.Token).ConfigureAwait(false);
        Assert.HasCount(1, events.Where(static record => record.EventType == nameof(StepUpdatedEvent) &&
            record.PayloadJson.Contains("workspace-session-restarted", StringComparison.Ordinal)).ToArray());

        async Task<AgentRunRequest> WaitForReplyAsync(Guid id, CancellationToken cancellationToken = default)
        {
            using CancellationTokenSource linked = CancellationTokenSource.CreateLinkedTokenSource(deadline.Token, cancellationToken);
            AgentRunRequest request = await adapter.Requests.Reader.ReadAsync(linked.Token).ConfigureAwait(false);
            TaskRecord? current;
            while ((current = await service.GetAsync(id, linked.Token).ConfigureAwait(false))?.Status == "running")
            {
                await Task.Delay(TimeSpan.FromMilliseconds(20), linked.Token).ConfigureAwait(false);
            }

            Assert.AreEqual("completed", current?.Status);
            return request;
        }
    }

    private sealed class WorkspaceConversationAgent : IAgentAdapter
    {
        private int _turn;

        public AgentDescriptor Descriptor { get; } = new("workspace-test", "Workspace test", "", AgentOrigin.External, "#000000", new(true, false, true, false));
        public Channel<AgentRunRequest> Requests { get; } = Channel.CreateUnbounded<AgentRunRequest>();

        public Task<AgentAvailability> CheckAvailabilityAsync(CancellationToken cancellationToken = default) =>
            Task.FromResult(new AgentAvailability(true));

        public async IAsyncEnumerable<AgentRunEvent> RunAsync(AgentRunRequest request, [EnumeratorCancellation] CancellationToken cancellationToken = default)
        {
            int turn = Interlocked.Increment(ref this._turn);
            await this.Requests.Writer.WriteAsync(request, cancellationToken).ConfigureAwait(false);
            yield return new SessionBoundEvent(request.ExternalSessionId ?? $"session-{turn}");
            yield return new TextDeltaEvent($"Original reply {turn}");
            yield return new RunCompletedEvent("Completed");
        }
    }

    private sealed class GatedScheduleAgent(bool fail, bool interrupt = false) : IAgentAdapter
    {
        public AgentDescriptor Descriptor { get; } = new("schedule-test", "Schedule test", "", AgentOrigin.External, "#000000", new(true, false, false, false));
        public TaskCompletionSource<AgentRunRequest> Started { get; } = new(TaskCreationOptions.RunContinuationsAsynchronously);
        public TaskCompletionSource Finish { get; } = new(TaskCreationOptions.RunContinuationsAsynchronously);

        public Task<AgentAvailability> CheckAvailabilityAsync(CancellationToken cancellationToken = default) =>
            Task.FromResult(new AgentAvailability(true));

        public async IAsyncEnumerable<AgentRunEvent> RunAsync(AgentRunRequest request, [EnumeratorCancellation] CancellationToken cancellationToken = default)
        {
            yield return new TextDeltaEvent("Full scheduled response");
            yield return new ArtifactProducedEvent(new("report", "Report", "report.md", ArtifactType.Markdown));
            this.Started.TrySetResult(request);
            await this.Finish.Task.WaitAsync(cancellationToken).ConfigureAwait(false);
            if (interrupt)
            {
                throw new OperationCanceledException("Test dependency interrupted");
            }

            if (fail)
            {
                yield return new RunFailedEvent("report_failed", "Report failed.");
            }
        }
    }

    [TestMethod]
    public async Task MigratorProcess_CreatesSeedsAndPreservesUserDataOnRepeatAsync()
    {
        // Arrange
        string directory = Path.Combine(this._directory, "migrator");
        string databasePath = Path.Combine(directory, "peonyai.db");

        // Act
        (int firstExitCode, string firstOutput) = await RunMigratorAsync(directory).ConfigureAwait(false);

        // Assert
        Assert.AreEqual(0, firstExitCode, firstOutput);
        Assert.IsTrue(File.Exists(databasePath));

        // Arrange
        ServiceCollection services = new();
        services.AddPeonyAISqliteStorage(databasePath);
        using ServiceProvider provider = services.BuildServiceProvider();
        IProfileRepository profiles = provider.GetRequiredService<IProfileRepository>();
        UserProfile original = (await profiles.ListProfilesAsync().ConfigureAwait(false)).Single();
        UserProfile edited = await profiles.UpsertProfileAsync(original with { Name = "Preserved by standalone migrator" }).ConfigureAwait(false);
        ISkillPathRepository skills = provider.GetRequiredService<ISkillPathRepository>();
        SkillPathRecord originalSkill = (await skills.ListSkillPathsAsync().ConfigureAwait(false)).Single();
        Assert.AreEqual("default-skills", originalSkill.Id);
        Assert.IsTrue(originalSkill.BuiltIn);
        await skills.SetSkillPathEnabledAsync(originalSkill.Id, false).ConfigureAwait(false);
        IUserDefinedAgentRepository agents = provider.GetRequiredService<IUserDefinedAgentRepository>();
        UserDefinedAgent originalAgent = (await agents.ListUserDefinedAgentsAsync().ConfigureAwait(false)).Single();
        Assert.AreEqual("peony-agent", originalAgent.Id);
        Assert.AreEqual("Peony Agent", originalAgent.Name);
        StringAssert.Contains(originalAgent.Instructions, "## 工作原则\n\n");
        UserDefinedAgent editedAgent = originalAgent with { Name = "我的 Peony", Instructions = "保留我的修改", ModelProviderId = "provider", ModelId = "model", SkillIds = ["alpha"] };
        editedAgent = await agents.UpsertUserDefinedAgentAsync(editedAgent).ConfigureAwait(false);
        DbContextOptions<SqliteContext> options = new DbContextOptionsBuilder<SqliteContext>().UseSqlite($"Data Source={databasePath}").Options;
        await using SqliteContext context = new(options);
        string[] before = (await context.Database.GetAppliedMigrationsAsync().ConfigureAwait(false)).ToArray();

        // Act
        (int repeatedExitCode, string repeatedOutput) = await RunMigratorAsync(directory).ConfigureAwait(false);
        string[] after = (await context.Database.GetAppliedMigrationsAsync().ConfigureAwait(false)).ToArray();

        // Assert
        Assert.AreEqual(0, repeatedExitCode, repeatedOutput);
        Assert.HasCount(3, before);
        CollectionAssert.AreEqual(before, after);
        Assert.AreEqual(edited, (await profiles.ListProfilesAsync().ConfigureAwait(false)).Single());
        Assert.AreEqual(originalSkill with { Enabled = false }, (await skills.ListSkillPathsAsync().ConfigureAwait(false)).Single());
        UserDefinedAgent loadedAgent = (await agents.ListUserDefinedAgentsAsync().ConfigureAwait(false)).Single();
        Assert.AreEqual(editedAgent, loadedAgent with { SkillIds = editedAgent.SkillIds });
        CollectionAssert.AreEqual(editedAgent.SkillIds.ToArray(), loadedAgent.SkillIds.ToArray());
    }

    [TestMethod]
    public async Task MigratorProcess_RejectsUnmanagedDatabaseAndPreservesDataAsync()
    {
        // Arrange
        string directory = Path.Combine(this._directory, "unmanaged");
        Directory.CreateDirectory(directory);
        await using SqliteConnection connection = new($"Data Source={Path.Combine(directory, "peonyai.db")}");
        await connection.OpenAsync().ConfigureAwait(false);
        await using SqliteCommand command = connection.CreateCommand();
        command.CommandText = "CREATE TABLE legacy (value TEXT NOT NULL); INSERT INTO legacy VALUES ('preserved');";
        await command.ExecuteNonQueryAsync().ConfigureAwait(false);

        // Act
        (int exitCode, string output) = await RunMigratorAsync(directory).ConfigureAwait(false);

        // Assert
        Assert.AreNotEqual(0, exitCode, output);
        command.CommandText = "SELECT value FROM legacy;";
        Assert.AreEqual("preserved", await command.ExecuteScalarAsync().ConfigureAwait(false));
        command.CommandText = "SELECT COUNT(*) FROM sqlite_master WHERE type = 'table' AND name <> 'legacy';";
        Assert.AreEqual(0L, await command.ExecuteScalarAsync().ConfigureAwait(false));
    }

    [TestMethod]
    [DataRow("Unsupported", "sentinel-secret")]
    [DataRow("SqlServer", null)]
    [DataRow("PostgreSql", null)]
    [DataRow("SqlServer", "Unknown=sentinel-secret")]
    [DataRow("PostgreSql", "Unknown=sentinel-secret")]
    public async Task MigratorProcess_InvalidConfigurationFailsWithoutExposingCredentialsAsync(string selectedProvider, string? connectionString)
    {
        // Arrange
        string directory = Path.Combine(this._directory, "invalid-migrator");

        // Act
        (int exitCode, string output) = await RunMigratorAsync(directory, selectedProvider, connectionString).ConfigureAwait(false);

        // Assert
        Assert.AreNotEqual(0, exitCode, output);
        Assert.IsFalse(output.Contains("sentinel-secret", StringComparison.Ordinal));
        Assert.IsFalse(File.Exists(Path.Combine(directory, "peonyai.db")));
    }

    [TestMethod]
    public async Task MigrationExecutor_RunsContributorsAfterMigrationInRegistrationOrderAsync()
    {
        List<string> calls = [];
        DatabaseMigrationResult expected = new() { TotalAppliedInDatabase = 2 };
        DelegateDatabaseMigrator migrator = new(token =>
        {
            calls.Add("migration");
            return Task.FromResult(expected);
        });
        DelegateSeedDataContributor first = new(token =>
        {
            calls.Add("first");
            return Task.CompletedTask;
        });
        DelegateSeedDataContributor second = new(token =>
        {
            calls.Add("second");
            return Task.CompletedTask;
        });
        DatabaseMigrationExecutor executor = new(migrator, [first, second]);

        DatabaseMigrationResult actual = await executor.MigrateAsync().ConfigureAwait(false);

        Assert.AreSame(expected, actual);
        CollectionAssert.AreEqual(new[] { "migration", "first", "second" }, calls);
    }

    [TestMethod]
    [DataRow(true)]
    [DataRow(false)]
    public async Task MigrationExecutor_PropagatesFailureAndStopsFollowingContributorsAsync(bool migrationFails)
    {
        List<string> calls = [];
        InvalidOperationException failure = new("test failure");
        DelegateDatabaseMigrator migrator = new(token =>
        {
            calls.Add("migration");
            return migrationFails ? Task.FromException<DatabaseMigrationResult>(failure) : Task.FromResult(new DatabaseMigrationResult());
        });
        DelegateSeedDataContributor first = new(token =>
        {
            calls.Add("first");
            return Task.FromException(failure);
        });
        DelegateSeedDataContributor second = new(token =>
        {
            calls.Add("second");
            return Task.CompletedTask;
        });
        DatabaseMigrationExecutor executor = new(migrator, [first, second]);

        InvalidOperationException actual = await Assert.ThrowsAsync<InvalidOperationException>(() => executor.MigrateAsync()).ConfigureAwait(false);

        Assert.AreSame(failure, actual);
        CollectionAssert.AreEqual(migrationFails ? new[] { "migration" } : new[] { "migration", "first" }, calls);
    }

    [TestMethod]
    [DataRow(0)]
    [DataRow(1)]
    [DataRow(2)]
    public async Task MigrationExecutor_PropagatesCancellationAtEachStageAsync(int canceledStage)
    {
        using CancellationTokenSource cancellation = new();
        List<string> calls = [];
        DelegateDatabaseMigrator migrator = new(token =>
        {
            Assert.AreEqual(cancellation.Token, token);
            calls.Add("migration");
            if (canceledStage == 0)
            {
                cancellation.Cancel();
            }

            return Task.FromResult(new DatabaseMigrationResult());
        });
        DelegateSeedDataContributor first = new(token =>
        {
            Assert.AreEqual(cancellation.Token, token);
            calls.Add("first");
            if (canceledStage == 1)
            {
                cancellation.Cancel();
            }

            return Task.CompletedTask;
        });
        DelegateSeedDataContributor second = new(token =>
        {
            Assert.AreEqual(cancellation.Token, token);
            calls.Add("second");
            cancellation.Cancel();
            return Task.CompletedTask;
        });
        DatabaseMigrationExecutor executor = new(migrator, [first, second]);

        OperationCanceledException actual = await Assert.ThrowsAsync<OperationCanceledException>(() => executor.MigrateAsync(cancellation.Token)).ConfigureAwait(false);

        Assert.AreEqual(cancellation.Token, actual.CancellationToken);
        CollectionAssert.AreEqual(new[] { "migration", "first", "second" }.Take(canceledStage + 1).ToArray(), calls);
    }

    internal static async Task InitializeDatabaseAsync(string directory)
    {
        (int exitCode, string output) = await RunMigratorAsync(directory).ConfigureAwait(false);
        Assert.AreEqual(0, exitCode, output);
    }

    private static async Task<(int ExitCode, string Output)> RunMigratorAsync(string directory, string selectedProvider = "Sqlite", string? connectionString = null)
    {
        string assembly = Path.Combine(AppContext.BaseDirectory, "PeonyAI.Migrator.dll");
        Assert.IsTrue(File.Exists(assembly), "The standalone migrator must be built and copied to the test output.");
        ProcessStartInfo startInfo = new("dotnet")
        {
            UseShellExecute = false,
            RedirectStandardOutput = true,
            RedirectStandardError = true,
            WorkingDirectory = AppContext.BaseDirectory,
        };
        startInfo.ArgumentList.Add(assembly);
        startInfo.Environment["PEONYAI_DATA_DIR"] = directory;
        startInfo.Environment["PEONYAI_DATABASE_PROVIDER"] = selectedProvider;
        startInfo.Environment["PEONYAI_DATABASE_CONNECTION_STRING"] = connectionString ?? string.Empty;
        startInfo.Environment["DOTNET_ENVIRONMENT"] = "Production";
        using Process process = new() { StartInfo = startInfo };
        Assert.IsTrue(process.Start());
        Task<string> outputTask = process.StandardOutput.ReadToEndAsync();
        Task<string> errorTask = process.StandardError.ReadToEndAsync();
        try
        {
            await process.WaitForExitAsync().WaitAsync(TimeSpan.FromSeconds(30)).ConfigureAwait(false);
            string standardOutput = await outputTask.ConfigureAwait(false);
            string standardError = await errorTask.ConfigureAwait(false);
            return (process.ExitCode, standardOutput + standardError);
        }
        finally
        {
            if (!process.HasExited)
            {
                process.Kill(entireProcessTree: true);
                await process.WaitForExitAsync().WaitAsync(TimeSpan.FromSeconds(10)).ConfigureAwait(false);
            }
        }
    }

    private sealed class UnmigratedContext(DbContextOptions<UnmigratedContext> options) : PeonyAIDbContext(options);

    private sealed class DelegateDatabaseMigrator(Func<CancellationToken, Task<DatabaseMigrationResult>> migrate) : IDatabaseMigrator
    {
        public Task<DatabaseMigrationResult> MigrateAsync(CancellationToken cancellationToken = default) => migrate(cancellationToken);
    }

    private sealed class DelegateSeedDataContributor(Func<CancellationToken, Task> seed) : IDatabaseSeedDataContributor
    {
        public Task SeedAsync(CancellationToken cancellationToken = default) => seed(cancellationToken);
    }

    private sealed class DelegateDbContextFactory(Func<PeonyAIDbContext> build) : IPeonyAIDbContextFactory
    {
        public PeonyAIDbContext Build() => build();
    }
}
