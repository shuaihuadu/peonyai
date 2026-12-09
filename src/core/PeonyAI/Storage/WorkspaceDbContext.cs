// Copyright (c) ShuaiHua Du. All rights reserved.

using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.ChangeTracking;
using Microsoft.EntityFrameworkCore.Metadata;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using Microsoft.EntityFrameworkCore.Storage.ValueConversion;

namespace PeonyAI;

internal abstract class WorkspaceDbContext : DbContext
{
    internal string? ConnectionString { get; init; }

    protected override void OnModelCreating(ModelBuilder modelBuilder)
    {
        bool sqlite = this.Database.IsSqlite();
        bool postgres = this.Database.IsNpgsql();
        EntityTypeBuilder<UserProfile> profiles = modelBuilder.Entity<UserProfile>();
        profiles.ToTable("profiles");
        EntityTypeBuilder<ModelProviderConfig> providers = modelBuilder.Entity<ModelProviderConfig>();
        providers.ToTable("model_providers");
        providers.Property(row => row.Type).HasColumnName("provider_kind");
        providers.Property(row => row.AuthenticationMethod).HasColumnName("authentication_kind").HasDefaultValue(ModelAuthenticationMethod.ApiKey);
        EntityTypeBuilder<UserDefinedAgent> agents = modelBuilder.Entity<UserDefinedAgent>();
        agents.ToTable("custom_agents");
        agents.Property(row => row.SkillIds).HasColumnName("skill_ids_json").HasConversion(
            ids => JsonSerializer.Serialize(ids, JsonSerializerOptions.Default),
            json => JsonSerializer.Deserialize<string[]>(json, JsonSerializerOptions.Default)!,
            new ValueComparer<IReadOnlyList<string>>((left, right) => left!.SequenceEqual(right!),
                ids => ids.Aggregate(0, (hash, id) => HashCode.Combine(hash, id)), ids => ids.ToArray()));
        EntityTypeBuilder<FolderInfo> folders = modelBuilder.Entity<FolderInfo>();
        folders.ToTable("folders");
        EntityTypeBuilder<SkillPathRecord> paths = modelBuilder.Entity<SkillPathRecord>();
        paths.ToTable("skill_paths");
        this.ConfigurePath(folders);
        this.ConfigurePath(paths);
        EntityTypeBuilder<TaskRecord> tasks = modelBuilder.Entity<TaskRecord>();
        tasks.ToTable("tasks");
        tasks.HasOne<FolderInfo>().WithMany().HasForeignKey(row => row.FolderId).OnDelete(DeleteBehavior.Cascade);
        EntityTypeBuilder<TaskEventRecord> events = modelBuilder.Entity<TaskEventRecord>();
        events.ToTable("task_events").HasKey(row => row.Seq);
        events.Property(row => row.Seq).ValueGeneratedOnAdd();
        events.HasOne<TaskRecord>().WithMany().HasForeignKey(row => row.TaskId).OnDelete(DeleteBehavior.Cascade);
        events.HasIndex(row => new { row.TaskId, row.Seq }).HasDatabaseName("ix_task_events_task_seq");
        EntityTypeBuilder<FileChangeRecord> changes = modelBuilder.Entity<FileChangeRecord>();
        changes.ToTable("file_changes");
        changes.Property(row => row.DiffPreview).HasColumnName("diff_json");
        changes.HasOne<TaskRecord>().WithMany().HasForeignKey(row => row.TaskId).OnDelete(DeleteBehavior.Cascade);
        EntityTypeBuilder<ApprovalEntity> approvals = modelBuilder.Entity<ApprovalEntity>();
        approvals.ToTable("approvals");
        approvals.HasOne<TaskRecord>().WithMany().HasForeignKey(row => row.TaskId).OnDelete(DeleteBehavior.Cascade);
        modelBuilder.Entity<McpServerDefinition>().ToTable("mcp_servers");
        modelBuilder.Entity<ScheduleDefinition>().ToTable("schedules");
        EntityTypeBuilder<ScheduleRunRecord> runs = modelBuilder.Entity<ScheduleRunRecord>();
        runs.ToTable("schedule_runs");
        runs.HasOne<ScheduleDefinition>().WithMany().HasForeignKey(row => row.ScheduleId).OnDelete(DeleteBehavior.Cascade);
        EntityTypeBuilder<AppSettingEntity> settings = modelBuilder.Entity<AppSettingEntity>();
        settings.ToTable("app_settings").HasKey(row => row.Key);
        settings.Property(row => row.Value).HasColumnName("value_json");
        if (postgres)
        {
            agents.Property(row => row.SkillIds).HasColumnType("jsonb");
            events.Property(row => row.PayloadJson).HasColumnType("json");
            settings.Property(row => row.Value).HasColumnType("json");
        }

        ValueConverter<DateTimeOffset, string> timestamp = new(
            value => value.ToUniversalTime().ToString("O", CultureInfo.InvariantCulture),
            value => DateTimeOffset.Parse(value, CultureInfo.InvariantCulture));
        foreach (IMutableEntityType entity in modelBuilder.Model.GetEntityTypes())
        {
            foreach (IMutableProperty property in entity.GetProperties())
            {
                if (property.FindAnnotation(RelationalAnnotationNames.ColumnName) is null)
                {
                    property.SetColumnName(JsonNamingPolicy.SnakeCaseLower.ConvertName(property.Name));
                }

                Type type = Nullable.GetUnderlyingType(property.ClrType) ?? property.ClrType;
                if (type.IsEnum || (sqlite && type == typeof(Guid)))
                {
                    property.SetProviderClrType(typeof(string));
                }
                else if (sqlite && type == typeof(DateTimeOffset))
                {
                    property.SetValueConverter(timestamp);
                }
                else if (postgres && type == typeof(DateTimeOffset))
                {
                    property.SetValueConverter(new ValueConverter<DateTimeOffset, DateTimeOffset>(value => value.ToUniversalTime(), value => value));
                }
            }
        }
    }

    private void ConfigurePath<TEntity>(EntityTypeBuilder<TEntity> entity) where TEntity : class
    {
        if (this.Database.IsSqlServer())
        {
            entity.Property<string>("Path").UseCollation("Latin1_General_100_BIN2");
            entity.Property<byte[]>("PathHash").HasColumnType("binary(32)")
                .HasComputedColumnSql("CONVERT(binary(32), HASHBYTES('SHA2_256', [path]))", stored: true);
            entity.HasIndex("PathHash").IsUnique();
        }
        else if (this.Database.IsNpgsql())
        {
            entity.Property<string>("PathHash").HasComputedColumnSql("md5(path)", stored: true);
            entity.HasIndex("PathHash").IsUnique();
        }
        else
        {
            entity.HasIndex("Path").IsUnique();
        }
    }
}