// Copyright (c) ShuaiHua Du. All rights reserved.

using System.Text.Json;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.ChangeTracking;
using Microsoft.EntityFrameworkCore.Metadata;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace PeonyAI;

/// <summary>定义各关系数据库共用的工作区模型。</summary>
public abstract class WorkspaceDbContext : DbContext
{
    /// <summary>在迁移前准备数据库，例如接管历史文件。</summary>
    protected internal virtual Task PrepareDatabaseAsync(CancellationToken cancellationToken) => Task.CompletedTask;

    /// <summary>识别可以重新执行整个事务的数据库写入冲突。</summary>
    protected internal virtual bool IsWriteConflict(Exception exception) => false;

    /// <inheritdoc />
    protected override void OnModelCreating(ModelBuilder modelBuilder)
    {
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

        this.ConfigurePaths(folders);
        this.ConfigurePaths(paths);
        foreach (IMutableEntityType entity in modelBuilder.Model.GetEntityTypes())
        {
            foreach (IMutableProperty property in entity.GetProperties())
            {
                if (property.FindAnnotation(RelationalAnnotationNames.ColumnName) is null)
                {
                    property.SetColumnName(JsonNamingPolicy.SnakeCaseLower.ConvertName(property.Name));
                }

                Type type = Nullable.GetUnderlyingType(property.ClrType) ?? property.ClrType;
                if (type.IsEnum)
                {
                    property.SetProviderClrType(typeof(string));
                }
            }
        }
    }

    /// <summary>配置路径唯一索引。</summary>
    protected virtual void ConfigurePaths<TEntity>(EntityTypeBuilder<TEntity> entity) where TEntity : class => entity.HasIndex("Path").IsUnique();
}
