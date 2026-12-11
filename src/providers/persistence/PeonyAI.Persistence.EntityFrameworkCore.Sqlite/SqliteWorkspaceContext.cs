// Copyright (c) ShuaiHua Du. All rights reserved.

namespace PeonyAI.Persistence.EntityFrameworkCore.Sqlite;

/// <summary>提供 SQLite 文件数据库连接、表名以及 GUID 和时间的文本映射。</summary>
/// <param name="options">包含 SQLite 连接设置的上下文选项。</param>
public sealed class SqliteWorkspaceContext(DbContextOptions<SqliteWorkspaceContext> options) : PeonyAIDbContext(options)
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
        // 固定为 UTC 和往返格式，使文本时间的排序与实际时间顺序一致。
        ValueConverter<DateTimeOffset, string> timestamp = new(value => value.ToUniversalTime().ToString("O", CultureInfo.InvariantCulture), value => DateTimeOffset.Parse(value, CultureInfo.InvariantCulture));
        foreach (IMutableProperty property in modelBuilder.Model.GetEntityTypes().SelectMany(entity => entity.GetProperties()))
        {
            Type type = Nullable.GetUnderlyingType(property.ClrType) ?? property.ClrType;
            if (type == typeof(Guid))
            {
                property.SetProviderClrType(typeof(string));
            }
            else if (type == typeof(DateTimeOffset))
            {
                property.SetValueConverter(timestamp);
            }
        }
    }
}
