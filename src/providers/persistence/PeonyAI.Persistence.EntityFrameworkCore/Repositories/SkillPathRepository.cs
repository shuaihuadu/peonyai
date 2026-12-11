// Copyright (c) ShuaiHua Du. All rights reserved.

namespace PeonyAI.Persistence.EntityFrameworkCore;

/// <summary>持久化技能目录与扫描开关。</summary>
/// <param name="dbContextFactory">创建独立数据库上下文的工厂。</param>
internal sealed class SkillPathRepository(IPeonyAIDbContextFactory dbContextFactory) : ISkillPathRepository
{
    /// <inheritdoc />
    public async Task<IReadOnlyList<SkillPathRecord>> ListSkillPathsAsync(CancellationToken cancellationToken = default)
    {
        await using PeonyAIDbContext context = dbContextFactory.Build();
        List<SkillPathEntity> entities = await context.Set<SkillPathEntity>().AsNoTracking()
            .OrderByDescending(row => row.BuiltIn).ThenBy(row => row.CreatedAt).ToListAsync(cancellationToken).ConfigureAwait(false);
        return entities.Select(ToModel).ToArray();
    }

    /// <inheritdoc />
    public async Task<SkillPathRecord> AddSkillPathAsync(string path, bool enabled, CancellationToken cancellationToken = default)
    {
        await using PeonyAIDbContext context = dbContextFactory.Build();
        SkillPathEntity? entity = await context.Set<SkillPathEntity>().AsTracking().SingleOrDefaultAsync(row => row.Path == path, cancellationToken).ConfigureAwait(false);
        if (entity is null)
        {
            entity = new SkillPathEntity { Id = $"sp-{Guid.CreateVersion7():N}", Path = path, CreatedAt = DateTimeOffset.UtcNow };
            context.Add(entity);
        }

        entity.Enabled = enabled;
        await context.SaveChangesAsync(cancellationToken).ConfigureAwait(false);
        return ToModel(entity);
    }

    /// <inheritdoc />
    public async Task<bool> SetSkillPathEnabledAsync(string id, bool enabled, CancellationToken cancellationToken = default)
    {
        await using PeonyAIDbContext context = dbContextFactory.Build();
        return await context.Set<SkillPathEntity>().Where(row => row.Id == id).ExecuteUpdateAsync(update => update.SetProperty(row => row.Enabled, enabled), cancellationToken).ConfigureAwait(false) > 0;
    }

    /// <inheritdoc />
    public async Task<bool> DeleteSkillPathAsync(string id, CancellationToken cancellationToken = default)
    {
        await using PeonyAIDbContext context = dbContextFactory.Build();
        return await context.Set<SkillPathEntity>().Where(row => row.Id == id).ExecuteDeleteAsync(cancellationToken).ConfigureAwait(false) > 0;
    }

    private static SkillPathRecord ToModel(SkillPathEntity entity) => new(entity.Id, entity.Path, entity.Enabled, entity.BuiltIn, entity.CreatedAt);
}
