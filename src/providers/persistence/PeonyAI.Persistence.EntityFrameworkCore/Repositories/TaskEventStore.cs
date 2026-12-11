// Copyright (c) ShuaiHua Du. All rights reserved.

namespace PeonyAI.Persistence.EntityFrameworkCore;

/// <summary>追加任务事件，并按数据库生成的序号增量读取事件流。</summary>
/// <param name="dbContextFactory">创建独立数据库上下文的工厂。</param>
internal sealed class TaskEventStore(IPeonyAIDbContextFactory dbContextFactory) : ITaskEventStore
{
    /// <inheritdoc />
    public async Task<TaskEventRecord> AppendTaskEventAsync(Guid taskId, string eventType, string payloadJson, CancellationToken cancellationToken = default)
    {
        TaskEventEntity entity = new()
        {
            TaskId = taskId, EventType = eventType, Payload = payloadJson, CreatedAt = DateTimeOffset.UtcNow,
        };
        await using PeonyAIDbContext context = dbContextFactory.Build();
        context.Add(entity);
        await context.SaveChangesAsync(cancellationToken).ConfigureAwait(false);
        return ToModel(entity);
    }

    /// <inheritdoc />
    public async Task<IReadOnlyList<TaskEventRecord>> ListTaskEventsAsync(Guid taskId, long afterSeq = 0, CancellationToken cancellationToken = default)
    {
        await using PeonyAIDbContext context = dbContextFactory.Build();
        List<TaskEventEntity> entities = await context.Set<TaskEventEntity>().AsNoTracking()
            .Where(row => row.TaskId == taskId && row.Seq > afterSeq).OrderBy(row => row.Seq)
            .ToListAsync(cancellationToken).ConfigureAwait(false);
        return entities.Select(ToModel).ToArray();
    }

    private static TaskEventRecord ToModel(TaskEventEntity entity) => new(entity.Seq, entity.TaskId, entity.EventType, entity.Payload, entity.CreatedAt);
}
