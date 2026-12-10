// Copyright (c) ShuaiHua Du. All rights reserved.

using System.Text.Json;
using Microsoft.Data.Sqlite;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Infrastructure;
using Microsoft.EntityFrameworkCore.Metadata;
using Microsoft.EntityFrameworkCore.Migrations;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using PeonyAI.Api.Extensions;
using PeonyAI.EntityFrameworkCore;
using PeonyAI.EntityFrameworkCore.PostgreSql;
using PeonyAI.EntityFrameworkCore.SqlServer;
using PeonyAI.EntityFrameworkCore.Sqlite;
using SqliteContext = PeonyAI.EntityFrameworkCore.Sqlite.SqliteWorkspaceContext;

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
        this._databasePath = Path.Combine(this._directory, "workspace.db");
        ServiceCollection services = new();
        services.AddPeonyAISqliteStorage(this._databasePath);
        this._provider = services.BuildServiceProvider();
        await this._provider.GetRequiredService<DatabaseMigrator>().MigrateAsync().ConfigureAwait(false);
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
            Assert.AreEqual("PeonyAI.EntityFrameworkCore", implementation.GetType().Namespace);
            Assert.IsTrue(implementations.Add(implementation));
        }

        if (selectedProvider is null)
        {
            await provider.GetRequiredService<DatabaseMigrator>().MigrateAsync().ConfigureAwait(false);
            Assert.HasCount(1, await provider.GetRequiredService<IProfileRepository>().ListProfilesAsync().ConfigureAwait(false));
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
        string path = Path.Combine(this._directory, "new.db");
        DbContextOptions<SqliteContext> options = new DbContextOptionsBuilder<SqliteContext>().UseSqlite($"Data Source={path}").Options;
        DatabaseMigrator migrator = new(new DelegateDbContextFactory(() => new SqliteContext(options)));
        ServiceCollection services = new();
        services.AddPeonyAISqliteStorage(path);
        using ServiceProvider provider = services.BuildServiceProvider();

        // Act
        DatabaseMigrationResult first = await migrator.MigrateAsync().ConfigureAwait(false);
        Assert.HasCount(1, await provider.GetRequiredService<IProfileRepository>().ListProfilesAsync().ConfigureAwait(false));
        await provider.GetRequiredService<DatabaseMigrator>().MigrateAsync().ConfigureAwait(false);
        UserProfile profile = (await provider.GetRequiredService<IProfileRepository>().ListProfilesAsync().ConfigureAwait(false)).Single();
        UserProfile updatedProfile = await provider.GetRequiredService<IProfileRepository>().UpsertProfileAsync(profile with { Name = "Updated" }).ConfigureAwait(false);
        SkillPathRecord skill = (await provider.GetRequiredService<ISkillPathRepository>().ListSkillPathsAsync().ConfigureAwait(false)).Single();
        await provider.GetRequiredService<ISkillPathRepository>().SetSkillPathEnabledAsync(skill.Id, false).ConfigureAwait(false);
        await provider.GetRequiredService<DatabaseMigrator>().MigrateAsync().ConfigureAwait(false);
        DatabaseMigrationResult repeated = await migrator.MigrateAsync().ConfigureAwait(false);

        // Assert
        Assert.IsTrue(first.DatabaseCreated);
        Assert.IsFalse(first.IsUpToDate);
        Assert.HasCount(2, first.AppliedMigrations);
        Assert.AreEqual(2, first.TotalAppliedInDatabase);
        Assert.IsFalse(repeated.DatabaseCreated);
        Assert.IsTrue(repeated.IsUpToDate);
        Assert.HasCount(0, repeated.AppliedMigrations);
        Assert.AreEqual(2, repeated.TotalAppliedInDatabase);
        Assert.AreEqual(updatedProfile, (await provider.GetRequiredService<IProfileRepository>().ListProfilesAsync().ConfigureAwait(false)).Single());
        Assert.AreEqual(skill with { Enabled = false }, (await provider.GetRequiredService<ISkillPathRepository>().ListSkillPathsAsync().ConfigureAwait(false)).Single());
        SkillService service = new(provider.GetRequiredService<ISkillPathRepository>(), new SkillDirectoryScanner(provider.GetRequiredService<ISkillPathRepository>(), provider.GetRequiredService<IAppSettingsStore>()));
        Assert.IsFalse(await service.DeletePathAsync(skill.Id, CancellationToken.None).ConfigureAwait(false));
        Assert.IsTrue(await provider.GetRequiredService<ISkillPathRepository>().DeleteSkillPathAsync(skill.Id).ConfigureAwait(false));
    }

    [TestMethod]
    public async Task NamingConventionMigration_PreservesExistingDataAndSupportsRollbackAsync()
    {
        // Arrange
        string path = Path.Combine(this._directory, "naming-upgrade.db");
        DbContextOptions<SqliteContext> options = new DbContextOptionsBuilder<SqliteContext>().UseSqlite($"Data Source={path}").Options;
        await using SqliteContext context = new(options);
        string initialMigration = context.Database.GetMigrations().First();
        await context.GetService<IMigrator>().MigrateAsync(initialMigration).ConfigureAwait(false);
        ServiceCollection services = new();
        services.AddPeonyAISqliteStorage(path);
        using ServiceProvider provider = services.BuildServiceProvider();
        ModelProviderConfig modelProvider = await provider.GetRequiredService<IModelProviderRepository>().UpsertModelProviderAsync(
            new("provider", "Provider", ModelProviderType.AzureOpenAI, "https://example.com", "model", true, DateTimeOffset.UtcNow)
            {
                AuthenticationMethod = ModelAuthenticationMethod.AzureCli,
                SubscriptionId = "subscription",
            }).ConfigureAwait(false);
        FolderInfo folder = await provider.GetRequiredService<IFolderRepository>().UpsertFolderAsync(this._directory, "Workspace").ConfigureAwait(false);
        TaskRecord task = await provider.GetRequiredService<ITaskRepository>().CreateTaskAsync(folder.Id, "Task", "peony", AgentExecutionMode.PlanOnly, "queued").ConfigureAwait(false);
        TaskEventRecord taskEvent = await provider.GetRequiredService<ITaskEventStore>().AppendTaskEventAsync(task.Id, "Created", "{\"message\":\"preserved\"}").ConfigureAwait(false);
        FileChangeRecord change = new(Guid.CreateVersion7(), task.Id, "report.md", FileChangeType.Modified, null, "plain text diff", false, DateTimeOffset.UtcNow);
        await provider.GetRequiredService<IFileChangeRepository>().RecordFileChangeAsync(change).ConfigureAwait(false);

        // Act
        DatabaseMigrationResult result = await provider.GetRequiredService<DatabaseMigrator>().MigrateAsync().ConfigureAwait(false);

        // Assert
        Assert.HasCount(1, result.AppliedMigrations);
        Assert.AreEqual(2, result.TotalAppliedInDatabase);
        Assert.AreEqual(modelProvider, (await provider.GetRequiredService<IModelProviderRepository>().ListModelProvidersAsync().ConfigureAwait(false)).Single());
        Assert.AreEqual(folder, await provider.GetRequiredService<IFolderRepository>().GetFolderAsync(folder.Id).ConfigureAwait(false));
        Assert.AreEqual(task, await provider.GetRequiredService<ITaskRepository>().GetTaskAsync(task.Id).ConfigureAwait(false));
        Assert.AreEqual(taskEvent, (await provider.GetRequiredService<ITaskEventStore>().ListTaskEventsAsync(task.Id).ConfigureAwait(false)).Single());
        Assert.AreEqual(change, (await provider.GetRequiredService<IFileChangeRepository>().ListFileChangesAsync(task.Id).ConfigureAwait(false)).Single());

        // Act
        await context.GetService<IMigrator>().MigrateAsync(initialMigration).ConfigureAwait(false);

        // Assert
        Assert.HasCount(1, (await context.Database.GetAppliedMigrationsAsync().ConfigureAwait(false)).ToArray());
        Assert.AreEqual(modelProvider, (await provider.GetRequiredService<IModelProviderRepository>().ListModelProvidersAsync().ConfigureAwait(false)).Single());
        Assert.AreEqual(task, await provider.GetRequiredService<ITaskRepository>().GetTaskAsync(task.Id).ConfigureAwait(false));
        Assert.AreEqual(taskEvent, (await provider.GetRequiredService<ITaskEventStore>().ListTaskEventsAsync(task.Id).ConfigureAwait(false)).Single());
        Assert.AreEqual(change, (await provider.GetRequiredService<IFileChangeRepository>().ListFileChangesAsync(task.Id).ConfigureAwait(false)).Single());
    }

    [TestMethod]
    [DataRow(false)]
    [DataRow(true)]
    public async Task OfficialSeeding_RepeatedMigrationsPreserveUserDataAndFillEmptyTablesAsync(bool asynchronous)
    {
        // Arrange
        string path = Path.Combine(this._directory, $"seeding-{asynchronous}.db");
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

        // Assert
        Assert.AreEqual("default-profile", (await provider.GetRequiredService<IProfileRepository>().ListProfilesAsync().ConfigureAwait(false)).Single().Id);
        Assert.AreEqual("default-skills", (await provider.GetRequiredService<ISkillPathRepository>().ListSkillPathsAsync().ConfigureAwait(false)).Single().Id);
        await using SqliteContext finalContext = new(options);
        Assert.HasCount(2, (await finalContext.Database.GetAppliedMigrationsAsync().ConfigureAwait(false)).ToArray());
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
        foreach (IEntityType entity in entities)
        {
            Assert.AreEqual("PeonyAI.EntityFrameworkCore", entity.ClrType.Namespace);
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
        ScheduleDefinition schedule = new("schedule", "Schedule", "0 12 * * *", "peony", folder.Id, "Prompt", true, "Previous", DateTimeOffset.UtcNow);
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
    public async Task ProvidersAgentsMcpAndSchedules_RoundTripAndDeleteAsync()
    {
        // Arrange
        DateTimeOffset now = DateTimeOffset.UtcNow;
        FolderInfo folder = await this._provider.GetRequiredService<IFolderRepository>().UpsertFolderAsync(this._directory, "Workspace").ConfigureAwait(false);
        ModelProviderConfig provider = new("provider", "Provider", ModelProviderType.AzureOpenAI, "https://example.com", "model", true, now)
        {
            AuthenticationMethod = ModelAuthenticationMethod.AzureCli,
            SubscriptionId = "subscription",
        };
        UserDefinedAgent agent = new("agent", "Agent", "Description", "green", provider.Id, "model", "Instructions", ["one", "two"], now);
        McpServerDefinition server = new("mcp", "Server", McpTransportType.Stdio, "command", true, now);
        ScheduleDefinition schedule = new("schedule", "Schedule", "0 12 * * *", agent.Id, folder.Id, "Prompt", true, null, now) { TimeZoneId = " UTC " };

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
        Assert.AreEqual(provider.Type, loadedProvider.Type);
        Assert.AreEqual(provider.AuthenticationMethod, loadedProvider.AuthenticationMethod);
        Assert.AreEqual(provider.SubscriptionId, loadedProvider.SubscriptionId);
        CollectionAssert.AreEqual(new[] { "three" }, (await this._provider.GetRequiredService<IUserDefinedAgentRepository>().ListUserDefinedAgentsAsync().ConfigureAwait(false)).Single().SkillIds.ToArray());
        Assert.AreEqual(now, (await this._provider.GetRequiredService<IMcpServerRepository>().ListMcpServersAsync().ConfigureAwait(false)).Single().CreatedAt);
        ScheduleDefinition loadedSchedule = (await this._provider.GetRequiredService<IScheduleRepository>().ListSchedulesAsync().ConfigureAwait(false)).Single();
        Assert.AreEqual(" UTC ", loadedSchedule.TimeZoneId);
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
        Assert.HasCount(0, await this._provider.GetRequiredService<IUserDefinedAgentRepository>().ListUserDefinedAgentsAsync().ConfigureAwait(false));
        Assert.HasCount(0, await this._provider.GetRequiredService<IModelProviderRepository>().ListModelProvidersAsync().ConfigureAwait(false));
    }

    private sealed class UnmigratedContext(DbContextOptions<UnmigratedContext> options) : PeonyAIDbContext(options);

    private sealed class DelegateDbContextFactory(Func<PeonyAIDbContext> build) : IPeonyAIDbContextFactory
    {
        public PeonyAIDbContext Build() => build();
    }
}
