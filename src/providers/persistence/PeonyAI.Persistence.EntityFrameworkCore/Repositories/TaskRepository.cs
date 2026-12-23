// Copyright (c) ShuaiHua Du. All rights reserved.

namespace PeonyAI.Persistence.EntityFrameworkCore;

/// <summary>保存任务主记录及状态，不负责执行智能体或写入任务事件。</summary>
/// <param name="dbContextFactory">创建独立数据库上下文的工厂。</param>
internal sealed class TaskRepository(IPeonyAIDbContextFactory dbContextFactory) : ITaskRepository
{
    private static readonly SemaphoreSlim pinGate = new(1, 1);

    /// <inheritdoc />
    public async Task<IReadOnlyList<TaskRecord>> ListTasksAsync(CancellationToken cancellationToken = default)
    {
        await using PeonyAIDbContext context = dbContextFactory.Build();
        List<TaskEntity> entities = await OrderTasks(context.Set<TaskEntity>().AsNoTracking())
            .ToListAsync(cancellationToken).ConfigureAwait(false);
        return entities.Select(ToModel).ToArray();
    }

    /// <inheritdoc />
    public async Task<PagedResult<TaskRecord>> ListTaskPageAsync(int pageNumber, int pageSize, CancellationToken cancellationToken = default)
    {
        await using PeonyAIDbContext context = dbContextFactory.Build();
        return await OrderTasks(context.Set<TaskEntity>().AsNoTracking())
            .GetPagedResultAsync(pageNumber, pageSize, ToModel, cancellationToken: cancellationToken).ConfigureAwait(false);
    }

    /// <inheritdoc />
    public async Task<TaskRecord?> GetTaskAsync(Guid taskId, CancellationToken cancellationToken = default)
    {
        await using PeonyAIDbContext context = dbContextFactory.Build();
        TaskEntity? entity = await context.Set<TaskEntity>().AsNoTracking().SingleOrDefaultAsync(row => row.Id == taskId, cancellationToken).ConfigureAwait(false);
        return entity is null ? null : ToModel(entity);
    }

    /// <inheritdoc />
    public async Task<bool> RenameTaskAsync(Guid taskId, string title, CancellationToken cancellationToken = default)
    {
        await using PeonyAIDbContext context = dbContextFactory.Build();
        return await context.Set<TaskEntity>().Where(row => row.Id == taskId)
            .ExecuteUpdateAsync(update => update.SetProperty(row => row.Title, title), cancellationToken).ConfigureAwait(false) != 0;
    }

    /// <inheritdoc />
    public async Task<bool> DeleteTaskAsync(Guid taskId, CancellationToken cancellationToken = default)
    {
        await using PeonyAIDbContext context = dbContextFactory.Build();
        return await context.Set<TaskEntity>().Where(row => row.Id == taskId)
            .ExecuteDeleteAsync(cancellationToken).ConfigureAwait(false) != 0;
    }

    /// <inheritdoc />
    public async Task<bool> SetTaskPinnedAsync(Guid taskId, bool pinned, CancellationToken cancellationToken = default)
    {
        await using PeonyAIDbContext context = dbContextFactory.Build();
        IQueryable<TaskEntity> task = context.Set<TaskEntity>().Where(row => row.Id == taskId);
        if (!pinned)
        {
            return await task.ExecuteUpdateAsync(update => update.SetProperty(row => row.PinOrder, (long?)null), cancellationToken)
                .ConfigureAwait(false) != 0;
        }

        await pinGate.WaitAsync(cancellationToken).ConfigureAwait(false);
        try
        {
            return await context.Database.CreateExecutionStrategy().ExecuteAsync(async token =>
            {
                await using IDbContextTransaction transaction = await context.Database.BeginTransactionAsync(System.Data.IsolationLevel.Serializable, token)
                    .ConfigureAwait(false);
                long? latest = await context.Set<TaskEntity>().MaxAsync(row => row.PinOrder, token).ConfigureAwait(false);
                long next = (latest ?? 0) + 1;
                int affected = await task.ExecuteUpdateAsync(update => update.SetProperty(row => row.PinOrder, next), token).ConfigureAwait(false);
                await transaction.CommitAsync(token).ConfigureAwait(false);
                return affected != 0;
            }, cancellationToken).ConfigureAwait(false);
        }
        finally
        {
            pinGate.Release();
        }
    }

    /// <inheritdoc />
    public async Task<TaskRecord> CreateTaskAsync(Guid? folderId, string title, string agentId, AgentExecutionMode executionMode, string status, CancellationToken cancellationToken = default)
    {
        DateTimeOffset now = DateTimeOffset.UtcNow;
        TaskEntity entity = new()
        {
            Id = Guid.CreateVersion7(), FolderId = folderId, Title = title, AgentId = agentId,
            ExecutionMode = executionMode, Status = status, CreatedAt = now, UpdatedAt = now,
        };
        await using PeonyAIDbContext context = dbContextFactory.Build();
        context.Add(entity);
        await context.SaveChangesAsync(cancellationToken).ConfigureAwait(false);
        return ToModel(entity);
    }

    /// <inheritdoc />
    public async Task UpdateTaskStateAsync(Guid taskId, string status, string? externalSessionId = null, CancellationToken cancellationToken = default)
    {
        await using PeonyAIDbContext context = dbContextFactory.Build();
        DateTimeOffset now = DateTimeOffset.UtcNow;
        // 未提供外部会话标识只更新状态，不能清除已经关联的运行时会话。
        await context.Set<TaskEntity>().Where(row => row.Id == taskId).ExecuteUpdateAsync(update => update.SetProperty(row => row.Status, status)
            .SetProperty(row => row.ExternalSessionId, row => externalSessionId ?? row.ExternalSessionId).SetProperty(row => row.UpdatedAt, now), cancellationToken).ConfigureAwait(false);
    }

    private static IOrderedQueryable<TaskEntity> OrderTasks(IQueryable<TaskEntity> query) =>
        query.OrderByDescending(row => row.PinOrder != null).ThenByDescending(row => row.PinOrder)
            .ThenByDescending(row => row.UpdatedAt).ThenByDescending(row => row.Id);

    private static TaskRecord ToModel(TaskEntity entity) =>
        new(entity.Id, entity.FolderId, entity.Title, entity.AgentId, entity.ExecutionMode, entity.Status, entity.ExternalSessionId, entity.CreatedAt, entity.UpdatedAt)
        {
            PinOrder = entity.PinOrder,
        };
}
