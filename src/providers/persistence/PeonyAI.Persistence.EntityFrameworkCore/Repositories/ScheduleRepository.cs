// Copyright (c) ShuaiHua Du. All rights reserved.

namespace PeonyAI.Persistence.EntityFrameworkCore;

/// <summary>持久化定时计划与执行历史，支持原子保存执行记录及计划摘要。</summary>
/// <param name="dbContextFactory">创建独立数据库上下文的工厂。</param>
internal sealed class ScheduleRepository(IPeonyAIDbContextFactory dbContextFactory) : IScheduleRepository
{
    /// <inheritdoc />
    public async Task<IReadOnlyList<ScheduleDefinition>> ListSchedulesAsync(CancellationToken cancellationToken = default)
    {
        await using PeonyAIDbContext context = dbContextFactory.Build();
        List<ScheduleEntity> entities = await context.Set<ScheduleEntity>().AsNoTracking()
            .OrderByDescending(row => row.UpdatedAt).ToListAsync(cancellationToken).ConfigureAwait(false);
        return entities.Select(ToModel).ToArray();
    }

    /// <inheritdoc />
    public async Task<ScheduleDefinition> UpsertScheduleAsync(ScheduleDefinition schedule, CancellationToken cancellationToken = default)
    {
        await using PeonyAIDbContext context = dbContextFactory.Build();
        ScheduleEntity? existing = await context.Set<ScheduleEntity>().AsTracking().SingleOrDefaultAsync(row => row.Id == schedule.Id, cancellationToken).ConfigureAwait(false);
        ScheduleEntity entity = new()
        {
            Id = schedule.Id, Name = schedule.Name, Cadence = schedule.Cadence, AgentId = schedule.AgentId, FolderId = schedule.FolderId,
            Prompt = schedule.Prompt, Enabled = schedule.Enabled, LastRunSummary = schedule.LastRunSummary, UpdatedAt = DateTimeOffset.UtcNow,
            TimeZoneId = schedule.TimeZoneId,
        };
        if (existing is null)
        {
            context.Add(entity);
        }
        else
        {
            context.Entry(existing).CurrentValues.SetValues(entity);
        }

        await context.SaveChangesAsync(cancellationToken).ConfigureAwait(false);
        return ToModel(entity);
    }

    /// <inheritdoc />
    public async Task<bool> DeleteScheduleAsync(string id, CancellationToken cancellationToken = default)
    {
        await using PeonyAIDbContext context = dbContextFactory.Build();
        return await context.Set<ScheduleEntity>().Where(row => row.Id == id).ExecuteDeleteAsync(cancellationToken).ConfigureAwait(false) > 0;
    }

    /// <inheritdoc />
    public async Task<ScheduleRunRecord> RecordScheduleRunAsync(ScheduleRunRecord run, string? lastRunSummary, DateTimeOffset updatedAt, CancellationToken cancellationToken = default)
    {
        await using PeonyAIDbContext context = dbContextFactory.Build();
        await using IDbContextTransaction transaction = await context.Database.BeginTransactionAsync(cancellationToken).ConfigureAwait(false);
        ScheduleRunEntity entity = new() { Id = run.Id, ScheduleId = run.ScheduleId, Status = run.Status, Summary = run.Summary, ExecutedAt = run.ExecutedAt };
        await context.Set<ScheduleEntity>().Where(row => row.Id == run.ScheduleId).ExecuteUpdateAsync(update => update.SetProperty(row => row.LastRunSummary, lastRunSummary)
            .SetProperty(row => row.UpdatedAt, updatedAt), cancellationToken).ConfigureAwait(false);
        context.Add(entity);
        await context.SaveChangesAsync(cancellationToken).ConfigureAwait(false);
        await transaction.CommitAsync(cancellationToken).ConfigureAwait(false);
        return ToModel(entity);
    }

    /// <inheritdoc />
    public async Task<IReadOnlyList<ScheduleRunRecord>> ListScheduleRunsAsync(int limit = 50, CancellationToken cancellationToken = default)
    {
        await using PeonyAIDbContext context = dbContextFactory.Build();
        List<ScheduleRunEntity> entities = await context.Set<ScheduleRunEntity>().AsNoTracking()
            .OrderByDescending(row => row.ExecutedAt).Take(limit).ToListAsync(cancellationToken).ConfigureAwait(false);
        return entities.Select(ToModel).ToArray();
    }

    private static ScheduleDefinition ToModel(ScheduleEntity entity) =>
        new(entity.Id, entity.Name, entity.Cadence, entity.AgentId, entity.FolderId, entity.Prompt, entity.Enabled, entity.LastRunSummary, entity.UpdatedAt, entity.TimeZoneId);

    private static ScheduleRunRecord ToModel(ScheduleRunEntity entity) => new(entity.Id, entity.ScheduleId, entity.Status, entity.Summary, entity.ExecutedAt);
}
