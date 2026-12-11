// Copyright (c) ShuaiHua Du. All rights reserved.

namespace PeonyAI.Persistence.EntityFrameworkCore.PostgreSql;

/// <summary>提供 PostgreSQL 工作区连接与原生类型映射。</summary>
/// <param name="options">包含 PostgreSQL 连接设置的上下文选项。</param>
public sealed class PostgreSqlWorkspaceContext(DbContextOptions<PostgreSqlWorkspaceContext> options) : PeonyAIDbContext(options)
{
    /// <inheritdoc />
    protected override void OnModelCreating(ModelBuilder modelBuilder)
    {
        base.OnModelCreating(modelBuilder);
        modelBuilder.Entity<UserProfileEntity>().ToTable("profiles");
        modelBuilder.Entity<ModelProviderEntity>().ToTable("model_providers");
        modelBuilder.Entity<UserDefinedAgentEntity>().ToTable("custom_agents");
        modelBuilder.Entity<FolderEntity>().ToTable("folders");
        modelBuilder.Entity<SkillPathEntity>().ToTable("skill_paths");
        modelBuilder.Entity<TaskEntity>().ToTable("tasks");
        modelBuilder.Entity<TaskEventEntity>().ToTable("task_events");
        modelBuilder.Entity<FileChangeEntity>().ToTable("file_changes");
        modelBuilder.Entity<ApprovalEntity>().ToTable("approvals");
        modelBuilder.Entity<McpServerEntity>().ToTable("mcp_servers");
        modelBuilder.Entity<ScheduleEntity>().ToTable("schedules");
        modelBuilder.Entity<ScheduleRunEntity>().ToTable("schedule_runs");
        modelBuilder.Entity<AppSettingEntity>().ToTable("app_settings");
        modelBuilder.Entity<UserDefinedAgentEntity>().Property(row => row.SkillIds).HasColumnType("jsonb");
        modelBuilder.Entity<TaskEventEntity>().Property(row => row.Payload).HasColumnType("jsonb");
        modelBuilder.Entity<AppSettingEntity>().Property(row => row.Value).HasColumnType("jsonb");
        // Npgsql 的 timestamptz 写入要求零偏移；保留同一时刻并统一转换为 UTC。
        ValueConverter<DateTimeOffset, DateTimeOffset> timestamp = new(value => value.ToUniversalTime(), value => value);
        foreach (IMutableProperty property in modelBuilder.Model.GetEntityTypes().SelectMany(entity => entity.GetProperties()))
        {
            if ((Nullable.GetUnderlyingType(property.ClrType) ?? property.ClrType) == typeof(DateTimeOffset))
            {
                property.SetValueConverter(timestamp);
            }
        }
    }
}
