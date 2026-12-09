// Copyright (c) ShuaiHua Du. All rights reserved.

using System.Data;
using System.Linq.Expressions;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Storage;

namespace PeonyAI;

/// <summary>通过关系数据库持久化工作区；每个操作使用独立的上下文。</summary>
/// <param name="createContext">创建当前数据库的上下文。</param>
/// <param name="databasePath">数据库文件路径或不含凭据的数据库类型。</param>
public sealed class EntityFrameworkWorkspaceStore(Func<WorkspaceDbContext> createContext, string databasePath) : IWorkspaceStore
{
    /// <inheritdoc />
    public string DatabasePath { get; } = databasePath;

    /// <summary>运行数据库专用迁移，并在空表中写入工作区默认配置。</summary>
    public async Task InitializeAsync(CancellationToken cancellationToken = default)
    {
        await using WorkspaceDbContext context = createContext();
        await context.PrepareDatabaseAsync(cancellationToken).ConfigureAwait(false);
        await context.Database.MigrateAsync(cancellationToken).ConfigureAwait(false);
        await this.WriteAsync(async database =>
        {
            if (!await database.Set<UserProfile>().AnyAsync(cancellationToken).ConfigureAwait(false))
            {
                string name = string.IsNullOrWhiteSpace(Environment.UserName) ? "User" : Environment.UserName;
                database.Add(new UserProfile("default-profile", name, "个人用户", "concise", "", true, DateTimeOffset.UtcNow));
            }

            if (!await database.Set<SkillPathRecord>().AnyAsync(cancellationToken).ConfigureAwait(false))
            {
                string path = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.UserProfile), ".peonyai", "skills");
                database.Add(new SkillPathRecord("default-skills", path, true, true, DateTimeOffset.UtcNow));
            }

            return true;
        }, cancellationToken).ConfigureAwait(false);
    }

    /// <inheritdoc />
    public Task<IReadOnlyList<UserProfile>> ListProfilesAsync(CancellationToken cancellationToken = default) =>
        this.ListAsync<UserProfile>(rows => rows.OrderByDescending(row => row.IsActive).ThenByDescending(row => row.UpdatedAt), cancellationToken);

    /// <inheritdoc />
    public Task<UserProfile> UpsertProfileAsync(UserProfile profile, CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(profile);
        return this.WriteAsync(async database =>
        {
            if (profile.IsActive)
            {
                await database.Set<UserProfile>().Where(row => row.IsActive && row.Id != profile.Id)
                    .ExecuteUpdateAsync(update => update.SetProperty(row => row.IsActive, false), cancellationToken).ConfigureAwait(false);
            }

            return await MergeAsync<UserProfile>(database, row => row.Id == profile.Id, _ => profile with { UpdatedAt = DateTimeOffset.UtcNow }, cancellationToken).ConfigureAwait(false);
        }, cancellationToken);
    }

    /// <inheritdoc />
    public Task<IReadOnlyList<ModelProviderConfig>> ListModelProvidersAsync(CancellationToken cancellationToken = default) =>
        this.ListAsync<ModelProviderConfig>(rows => rows.OrderByDescending(row => row.UpdatedAt), cancellationToken);

    /// <inheritdoc />
    public Task<ModelProviderConfig> UpsertModelProviderAsync(ModelProviderConfig config, CancellationToken cancellationToken = default) =>
        this.UpsertAsync<ModelProviderConfig>(row => row.Id == config.Id, _ => config with { UpdatedAt = DateTimeOffset.UtcNow }, cancellationToken);

    /// <inheritdoc />
    public Task<bool> DeleteModelProviderAsync(string providerId, CancellationToken cancellationToken = default) =>
        this.DeleteAsync<ModelProviderConfig>(row => row.Id == providerId, cancellationToken);

    /// <inheritdoc />
    public Task<IReadOnlyList<UserDefinedAgent>> ListUserDefinedAgentsAsync(CancellationToken cancellationToken = default) =>
        this.ListAsync<UserDefinedAgent>(rows => rows.OrderByDescending(row => row.UpdatedAt), cancellationToken);

    /// <inheritdoc />
    public Task<UserDefinedAgent> UpsertUserDefinedAgentAsync(UserDefinedAgent agent, CancellationToken cancellationToken = default) =>
        this.UpsertAsync<UserDefinedAgent>(row => row.Id == agent.Id, _ => agent with { UpdatedAt = DateTimeOffset.UtcNow }, cancellationToken);

    /// <inheritdoc />
    public Task<bool> DeleteUserDefinedAgentAsync(string agentId, CancellationToken cancellationToken = default) =>
        this.DeleteAsync<UserDefinedAgent>(row => row.Id == agentId, cancellationToken);

    /// <inheritdoc />
    public Task<IReadOnlyList<FolderInfo>> ListFoldersAsync(CancellationToken cancellationToken = default) =>
        this.ListAsync<FolderInfo>(rows => rows.OrderByDescending(row => row.UpdatedAt), cancellationToken);

    /// <inheritdoc />
    public Task<FolderInfo?> GetFolderAsync(Guid folderId, CancellationToken cancellationToken = default) =>
        this.FindAsync<FolderInfo>(row => row.Id == folderId, cancellationToken);

    /// <inheritdoc />
    public Task<FolderInfo> UpsertFolderAsync(string path, string? name = null, CancellationToken cancellationToken = default)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(path);
        string fullPath = Path.GetFullPath(path);
        string displayName = string.IsNullOrWhiteSpace(name) ? Path.GetFileName(Path.TrimEndingDirectorySeparator(fullPath)) : name.Trim();
        return this.UpsertAsync<FolderInfo>(row => row.Path == fullPath, existing =>
        {
            DateTimeOffset now = DateTimeOffset.UtcNow;
            return new FolderInfo(existing?.Id ?? Guid.CreateVersion7(), string.IsNullOrWhiteSpace(displayName) ? fullPath : displayName, fullPath, existing?.CreatedAt ?? now, now);
        }, cancellationToken);
    }

    /// <inheritdoc />
    public Task<bool> DeleteFolderAsync(Guid folderId, CancellationToken cancellationToken = default) => this.DeleteAsync<FolderInfo>(row => row.Id == folderId, cancellationToken);

    /// <inheritdoc />
    public Task<IReadOnlyList<TaskRecord>> ListTasksAsync(CancellationToken cancellationToken = default) => this.ListAsync<TaskRecord>(rows => rows.OrderByDescending(row => row.UpdatedAt), cancellationToken);

    /// <inheritdoc />
    public Task<TaskRecord?> GetTaskAsync(Guid taskId, CancellationToken cancellationToken = default) => this.FindAsync<TaskRecord>(row => row.Id == taskId, cancellationToken);

    /// <inheritdoc />
    public Task<TaskRecord> CreateTaskAsync(Guid folderId, string title, string agentId, AgentExecutionMode executionMode, CancellationToken cancellationToken = default)
    {
        DateTimeOffset now = DateTimeOffset.UtcNow;
        return this.InsertAsync(new TaskRecord(Guid.CreateVersion7(), folderId, title.Trim(), agentId, executionMode, "running", null, now, now), cancellationToken);
    }

    /// <inheritdoc />
    public async Task UpdateTaskStateAsync(Guid taskId, string status, string? externalSessionId = null, CancellationToken cancellationToken = default)
    {
        await using WorkspaceDbContext database = createContext();
        DateTimeOffset now = DateTimeOffset.UtcNow;
        await database.Set<TaskRecord>().Where(row => row.Id == taskId).ExecuteUpdateAsync(update => update.SetProperty(row => row.Status, status)
            .SetProperty(row => row.ExternalSessionId, row => externalSessionId ?? row.ExternalSessionId).SetProperty(row => row.UpdatedAt, now), cancellationToken).ConfigureAwait(false);
    }

    /// <inheritdoc />
    public Task<TaskEventRecord> AppendTaskEventAsync(Guid taskId, string eventType, string payloadJson, CancellationToken cancellationToken = default) =>
        this.InsertAsync(new TaskEventRecord(0, taskId, eventType, payloadJson, DateTimeOffset.UtcNow), cancellationToken);

    /// <inheritdoc />
    public Task<IReadOnlyList<TaskEventRecord>> ListTaskEventsAsync(Guid taskId, long afterSeq = 0, CancellationToken cancellationToken = default) =>
        this.ListAsync<TaskEventRecord>(rows => rows.Where(row => row.TaskId == taskId && row.Seq > afterSeq).OrderBy(row => row.Seq), cancellationToken);

    /// <inheritdoc />
    public Task<IReadOnlyList<SkillPathRecord>> ListSkillPathsAsync(CancellationToken cancellationToken = default) =>
        this.ListAsync<SkillPathRecord>(rows => rows.OrderByDescending(row => row.BuiltIn).ThenBy(row => row.CreatedAt), cancellationToken);

    /// <inheritdoc />
    public Task<SkillPathRecord> AddSkillPathAsync(string path, CancellationToken cancellationToken = default)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(path);
        string trimmed = path.Trim();
        return this.UpsertAsync<SkillPathRecord>(row => row.Path == trimmed, existing => existing is null
            ? new SkillPathRecord($"sp-{Guid.CreateVersion7():N}", trimmed, true, false, DateTimeOffset.UtcNow) : existing with { Enabled = true }, cancellationToken);
    }

    /// <inheritdoc />
    public async Task<bool> SetSkillPathEnabledAsync(string id, bool enabled, CancellationToken cancellationToken = default)
    {
        await using WorkspaceDbContext database = createContext();
        return await database.Set<SkillPathRecord>().Where(row => row.Id == id).ExecuteUpdateAsync(update => update.SetProperty(row => row.Enabled, enabled), cancellationToken).ConfigureAwait(false) > 0;
    }

    /// <inheritdoc />
    public Task<bool> DeleteSkillPathAsync(string id, CancellationToken cancellationToken = default) => this.DeleteAsync<SkillPathRecord>(row => row.Id == id && !row.BuiltIn, cancellationToken);

    /// <inheritdoc />
    public Task<IReadOnlyList<McpServerDefinition>> ListMcpServersAsync(CancellationToken cancellationToken = default) =>
        this.ListAsync<McpServerDefinition>(rows => rows.OrderByDescending(row => row.CreatedAt), cancellationToken);

    /// <inheritdoc />
    public Task<McpServerDefinition> UpsertMcpServerAsync(McpServerDefinition server, CancellationToken cancellationToken = default) =>
        this.UpsertAsync<McpServerDefinition>(row => row.Id == server.Id, existing => server with { CreatedAt = existing?.CreatedAt ?? server.CreatedAt }, cancellationToken);

    /// <inheritdoc />
    public Task<bool> DeleteMcpServerAsync(string id, CancellationToken cancellationToken = default) => this.DeleteAsync<McpServerDefinition>(row => row.Id == id, cancellationToken);

    /// <inheritdoc />
    public Task<IReadOnlyList<ScheduleDefinition>> ListSchedulesAsync(CancellationToken cancellationToken = default) => this.ListAsync<ScheduleDefinition>(rows => rows.OrderByDescending(row => row.UpdatedAt), cancellationToken);

    /// <inheritdoc />
    public Task<ScheduleDefinition> UpsertScheduleAsync(ScheduleDefinition schedule, CancellationToken cancellationToken = default) =>
        this.UpsertAsync<ScheduleDefinition>(row => row.Id == schedule.Id, _ => schedule with { UpdatedAt = DateTimeOffset.UtcNow, TimeZoneId = string.IsNullOrWhiteSpace(schedule.TimeZoneId) ? null : schedule.TimeZoneId.Trim() }, cancellationToken);

    /// <inheritdoc />
    public Task<bool> DeleteScheduleAsync(string id, CancellationToken cancellationToken = default) => this.DeleteAsync<ScheduleDefinition>(row => row.Id == id, cancellationToken);

    /// <inheritdoc />
    public Task<ScheduleRunRecord> RecordScheduleRunAsync(string scheduleId, string status, string summary, CancellationToken cancellationToken = default) =>
        this.WriteAsync(async database =>
        {
            ScheduleRunRecord run = new($"run-{Guid.CreateVersion7():N}", scheduleId, status, summary, DateTimeOffset.UtcNow);
            await database.Set<ScheduleDefinition>().Where(row => row.Id == scheduleId).ExecuteUpdateAsync(update => update.SetProperty(row => row.LastRunSummary, summary)
                .SetProperty(row => row.UpdatedAt, run.ExecutedAt), cancellationToken).ConfigureAwait(false);
            database.Add(run);
            return run;
        }, cancellationToken);

    /// <inheritdoc />
    public Task<IReadOnlyList<ScheduleRunRecord>> ListScheduleRunsAsync(int limit = 50, CancellationToken cancellationToken = default) =>
        this.ListAsync<ScheduleRunRecord>(rows => rows.OrderByDescending(row => row.ExecutedAt).Take(Math.Clamp(limit, 1, 200)), cancellationToken);

    /// <inheritdoc />
    public Task<FileChangeRecord> RecordFileChangeAsync(FileChangeRecord record, CancellationToken cancellationToken = default) => this.InsertAsync(record, cancellationToken);

    /// <inheritdoc />
    public Task<IReadOnlyList<FileChangeRecord>> ListFileChangesAsync(Guid taskId, CancellationToken cancellationToken = default) =>
        this.ListAsync<FileChangeRecord>(rows => rows.Where(row => row.TaskId == taskId).OrderBy(row => row.CreatedAt), cancellationToken);

    /// <inheritdoc />
    public async Task<bool> MarkFileChangeRestoredAsync(Guid changeId, CancellationToken cancellationToken = default)
    {
        await using WorkspaceDbContext database = createContext();
        return await database.Set<FileChangeRecord>().Where(row => row.Id == changeId).ExecuteUpdateAsync(update => update.SetProperty(row => row.Restored, true), cancellationToken).ConfigureAwait(false) > 0;
    }

    /// <inheritdoc />
    public async Task<string?> GetSettingAsync(string key, CancellationToken cancellationToken = default)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(key);
        return (await this.FindAsync<AppSettingEntity>(row => row.Key == key, cancellationToken).ConfigureAwait(false))?.Value;
    }

    /// <inheritdoc />
    public Task SetSettingAsync(string key, string valueJson, CancellationToken cancellationToken = default)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(key);
        return this.UpsertAsync<AppSettingEntity>(row => row.Key == key, _ => new AppSettingEntity(key, valueJson), cancellationToken);
    }

    private async Task<IReadOnlyList<TEntity>> ListAsync<TEntity>(Func<IQueryable<TEntity>, IQueryable<TEntity>> query, CancellationToken cancellationToken) where TEntity : class
    {
        await using WorkspaceDbContext database = createContext();
        return await query(database.Set<TEntity>().AsNoTracking()).ToListAsync(cancellationToken).ConfigureAwait(false);
    }

    private async Task<TEntity?> FindAsync<TEntity>(Expression<Func<TEntity, bool>> predicate, CancellationToken cancellationToken) where TEntity : class
    {
        await using WorkspaceDbContext database = createContext();
        return await database.Set<TEntity>().AsNoTracking().SingleOrDefaultAsync(predicate, cancellationToken).ConfigureAwait(false);
    }

    private async Task<bool> DeleteAsync<TEntity>(Expression<Func<TEntity, bool>> predicate, CancellationToken cancellationToken) where TEntity : class
    {
        await using WorkspaceDbContext database = createContext();
        return await database.Set<TEntity>().Where(predicate).ExecuteDeleteAsync(cancellationToken).ConfigureAwait(false) > 0;
    }

    private async Task<TEntity> InsertAsync<TEntity>(TEntity row, CancellationToken cancellationToken) where TEntity : class
    {
        await using WorkspaceDbContext database = createContext();
        database.Add(row);
        await database.SaveChangesAsync(cancellationToken).ConfigureAwait(false);
        return row;
    }

    private Task<TEntity> UpsertAsync<TEntity>(Expression<Func<TEntity, bool>> predicate, Func<TEntity?, TEntity> merge, CancellationToken cancellationToken) where TEntity : class =>
        this.WriteAsync(database => MergeAsync(database, predicate, merge, cancellationToken), cancellationToken);

    private static async Task<TEntity> MergeAsync<TEntity>(WorkspaceDbContext database, Expression<Func<TEntity, bool>> predicate, Func<TEntity?, TEntity> merge, CancellationToken cancellationToken) where TEntity : class
    {
        TEntity? existing = await database.Set<TEntity>().SingleOrDefaultAsync(predicate, cancellationToken).ConfigureAwait(false);
        TEntity updated = merge(existing);
        if (existing is null)
        {
            database.Add(updated);
        }
        else
        {
            database.Entry(existing).CurrentValues.SetValues(updated);
        }

        return updated;
    }

    private async Task<TResult> WriteAsync<TResult>(Func<WorkspaceDbContext, Task<TResult>> write, CancellationToken cancellationToken)
    {
        for (int attempt = 0; ; attempt++)
        {
            await using WorkspaceDbContext database = createContext();
            try
            {
                await using IDbContextTransaction transaction = await database.Database.BeginTransactionAsync(IsolationLevel.Serializable, cancellationToken).ConfigureAwait(false);
                TResult result = await write(database).ConfigureAwait(false);
                await database.SaveChangesAsync(cancellationToken).ConfigureAwait(false);
                await transaction.CommitAsync(cancellationToken).ConfigureAwait(false);
                return result;
            }
            catch (Exception exception) when (attempt < 4 && database.IsWriteConflict(exception.GetBaseException()))
            {
                await Task.Delay(TimeSpan.FromMilliseconds(Random.Shared.Next(5, 25) * (attempt + 1)), cancellationToken).ConfigureAwait(false);
            }
        }
    }
}
