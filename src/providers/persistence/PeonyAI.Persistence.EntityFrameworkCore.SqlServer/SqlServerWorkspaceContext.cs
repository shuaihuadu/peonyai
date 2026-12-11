// Copyright (c) ShuaiHua Du. All rights reserved.

namespace PeonyAI.Persistence.EntityFrameworkCore.SqlServer;

/// <summary>提供 SQL Server 工作区连接、表名和原生 JSON 列映射，要求数据库支持 json 类型。</summary>
/// <param name="options">包含 SQL Server 连接设置的上下文选项。</param>
public sealed class SqlServerWorkspaceContext(DbContextOptions<SqlServerWorkspaceContext> options) : PeonyAIDbContext(options)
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
        modelBuilder.Entity<UserDefinedAgentEntity>().Property(row => row.SkillIds).HasColumnType("json");
        modelBuilder.Entity<TaskEventEntity>().Property(row => row.Payload).HasColumnType("json");
        // 包装原始 JSON 文本，使标量符合原生 json 的对象或数组要求，并保留文本格式。
        modelBuilder.Entity<AppSettingEntity>().Property(row => row.Value)
            .HasConversion(
                value => JsonSerializer.Serialize(new[] { value }, (JsonSerializerOptions?)null),
                value => JsonSerializer.Deserialize<string[]>(value, (JsonSerializerOptions?)null)![0])
            .HasColumnType("json");
    }
}
