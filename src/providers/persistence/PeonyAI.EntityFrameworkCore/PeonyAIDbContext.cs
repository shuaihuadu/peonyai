// Copyright (c) ShuaiHua Du. All rights reserved.

namespace PeonyAI.EntityFrameworkCore;

/// <summary>定义共用实体、关系、存储转换与蛇形命名约定；表名和数据库专属列类型由各 Provider 配置。</summary>
/// <param name="options">由 Provider 配置的数据库上下文选项。</param>
public abstract class PeonyAIDbContext(DbContextOptions options) : DbContext(options)
{
    /// <summary>获取用户资料集合。</summary>
    internal DbSet<UserProfileEntity> Profiles => this.Set<UserProfileEntity>();

    /// <summary>获取模型提供方集合。</summary>
    internal DbSet<ModelProviderEntity> ModelProviders => this.Set<ModelProviderEntity>();

    /// <summary>获取自定义智能体集合。</summary>
    internal DbSet<UserDefinedAgentEntity> CustomAgents => this.Set<UserDefinedAgentEntity>();

    /// <summary>获取工作目录集合。</summary>
    internal DbSet<FolderEntity> Folders => this.Set<FolderEntity>();

    /// <summary>获取技能目录集合。</summary>
    internal DbSet<SkillPathEntity> SkillPaths => this.Set<SkillPathEntity>();

    /// <summary>获取任务集合。</summary>
    internal DbSet<TaskEntity> Tasks => this.Set<TaskEntity>();

    /// <summary>获取任务事件集合。</summary>
    internal DbSet<TaskEventEntity> TaskEvents => this.Set<TaskEventEntity>();

    /// <summary>获取文件变更集合。</summary>
    internal DbSet<FileChangeEntity> FileChanges => this.Set<FileChangeEntity>();

    /// <summary>获取审批记录集合。</summary>
    internal DbSet<ApprovalEntity> Approvals => this.Set<ApprovalEntity>();

    /// <summary>获取 MCP 服务集合。</summary>
    internal DbSet<McpServerEntity> McpServers => this.Set<McpServerEntity>();

    /// <summary>获取定时计划集合。</summary>
    internal DbSet<ScheduleEntity> Schedules => this.Set<ScheduleEntity>();

    /// <summary>获取定时执行记录集合。</summary>
    internal DbSet<ScheduleRunEntity> ScheduleRuns => this.Set<ScheduleRunEntity>();

    /// <summary>获取应用设置集合。</summary>
    internal DbSet<AppSettingEntity> AppSettings => this.Set<AppSettingEntity>();

    /// <inheritdoc />
    protected override void OnConfiguring(DbContextOptionsBuilder optionsBuilder)
    {
        base.OnConfiguring(optionsBuilder);
        optionsBuilder
            .UseQueryTrackingBehavior(QueryTrackingBehavior.NoTracking)
            .UseSnakeCaseNamingConvention()
            .UseSeeding((context, _) => WorkspaceDatabaseInitializer.Seed(context))
            .UseAsyncSeeding((context, _, cancellationToken) => WorkspaceDatabaseInitializer.SeedAsync(context, cancellationToken));
    }

    /// <inheritdoc />
    protected override void OnModelCreating(ModelBuilder modelBuilder)
    {
        base.OnModelCreating(modelBuilder);
        modelBuilder.ApplyConfigurationsFromAssembly(typeof(PeonyAIDbContext).Assembly);
    }
}
