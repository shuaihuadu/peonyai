// Copyright (c) ShuaiHua Du. All rights reserved.

namespace PeonyAI.EntityFrameworkCore;

/// <summary>保存任务主记录及状态，不负责执行智能体或写入任务事件。</summary>
/// <param name="createContext">创建独立数据库上下文的工厂。</param>
internal sealed class TaskRepository(Func<PeonyAIDbContext> createContext) : ITaskRepository
{
    /// <inheritdoc />
    public async Task<IReadOnlyList<TaskRecord>> ListTasksAsync(CancellationToken cancellationToken = default)
    {
        await using PeonyAIDbContext context = createContext();
        List<TaskEntity> entities = await context.Set<TaskEntity>().AsNoTracking()
            .OrderByDescending(row => row.UpdatedAt).ToListAsync(cancellationToken).ConfigureAwait(false);
        return entities.Select(ToModel).ToArray();
    }

    /// <inheritdoc />
    public async Task<TaskRecord?> GetTaskAsync(Guid taskId, CancellationToken cancellationToken = default)
    {
        await using PeonyAIDbContext context = createContext();
        TaskEntity? entity = await context.Set<TaskEntity>().AsNoTracking().SingleOrDefaultAsync(row => row.Id == taskId, cancellationToken).ConfigureAwait(false);
        return entity is null ? null : ToModel(entity);
    }

    /// <inheritdoc />
    public async Task<TaskRecord> CreateTaskAsync(Guid folderId, string title, string agentId, AgentExecutionMode executionMode, string status, CancellationToken cancellationToken = default)
    {
        DateTimeOffset now = DateTimeOffset.UtcNow;
        TaskEntity entity = new()
        {
            Id = Guid.CreateVersion7(), FolderId = folderId, Title = title, AgentId = agentId,
            ExecutionMode = executionMode, Status = status, CreatedAt = now, UpdatedAt = now,
        };
        await using PeonyAIDbContext context = createContext();
        context.Add(entity);
        await context.SaveChangesAsync(cancellationToken).ConfigureAwait(false);
        return ToModel(entity);
    }

    /// <inheritdoc />
    public async Task UpdateTaskStateAsync(Guid taskId, string status, string? externalSessionId = null, CancellationToken cancellationToken = default)
    {
        await using PeonyAIDbContext context = createContext();
        DateTimeOffset now = DateTimeOffset.UtcNow;
        // 未提供外部会话标识只更新状态，不能清除已经关联的运行时会话。
        await context.Set<TaskEntity>().Where(row => row.Id == taskId).ExecuteUpdateAsync(update => update.SetProperty(row => row.Status, status)
            .SetProperty(row => row.ExternalSessionId, row => externalSessionId ?? row.ExternalSessionId).SetProperty(row => row.UpdatedAt, now), cancellationToken).ConfigureAwait(false);
    }

    private static TaskRecord ToModel(TaskEntity entity) =>
        new(entity.Id, entity.FolderId, entity.Title, entity.AgentId, entity.ExecutionMode, entity.Status, entity.ExternalSessionId, entity.CreatedAt, entity.UpdatedAt);
}
