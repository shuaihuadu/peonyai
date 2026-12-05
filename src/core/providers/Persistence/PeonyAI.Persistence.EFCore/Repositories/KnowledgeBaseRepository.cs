// Copyright (c) ShuaiHua Du. All rights reserved.

using PeonyAI.Persistence.EFCore.Mapping;

namespace PeonyAI.Persistence.EFCore.Repositories;

internal sealed class KnowledgeBaseRepository(PeonyAIDbContext db) : IKnowledgeBaseRepository
{
    public async Task<KnowledgeBase> AddKnowledgeBase(KnowledgeBase knowledgeBase, CancellationToken ct = default)
    {
        ArgumentNullException.ThrowIfNull(knowledgeBase);
        KnowledgeBaseEntity entity = knowledgeBase.ToEntity();
        db.Set<KnowledgeBaseEntity>().Add(entity);
        await db.SaveChangesAsync(ct).ConfigureAwait(false);
        return entity.ToModel();
    }

    public async Task<KnowledgeBase> UpdateKnowledgeBase(KnowledgeBase knowledgeBase, CancellationToken ct = default)
    {
        ArgumentNullException.ThrowIfNull(knowledgeBase);
        KnowledgeBaseEntity entity = knowledgeBase.ToEntity();
        db.Set<KnowledgeBaseEntity>().Attach(entity);
        db.Entry(entity).State = EntityState.Modified;
        await db.SaveChangesAsync(ct).ConfigureAwait(false);
        return entity.ToModel();
    }

    public async Task<KnowledgeBase> GetKnowledgeBase(Guid knowledgeBaseId, CancellationToken ct = default)
    {
        KnowledgeBaseEntity? entity = await db.Set<KnowledgeBaseEntity>()
            .AsNoTracking()
            .FirstOrDefaultAsync(knowledgeBase => knowledgeBase.Id == knowledgeBaseId, ct)
            .ConfigureAwait(false);

        return entity?.ToModel()
            ?? throw new KeyNotFoundException($"Knowledge base not found: id={knowledgeBaseId}");
    }

    public async Task<bool> DeleteKnowledgeBase(Guid knowledgeBaseId, CancellationToken ct = default)
    {
        KnowledgeBaseEntity? entity = await db.Set<KnowledgeBaseEntity>()
            .FindAsync([knowledgeBaseId], ct)
            .ConfigureAwait(false);
        if (entity is null)
        {
            return false;
        }

        db.Set<KnowledgeBaseEntity>().Remove(entity);
        await db.SaveChangesAsync(ct).ConfigureAwait(false);
        return true;
    }

    public async Task<PagedResult<KnowledgeBase>> ListKnowledgeBases(
        Pagination pagination,
        SortOrder sort,
        CancellationToken ct = default)
    {
        IOrderedQueryable<KnowledgeBaseEntity> query = db.Set<KnowledgeBaseEntity>()
            .AsNoTracking()
            .ApplySort(sort, FieldSelector);
        long total = await query.LongCountAsync(ct).ConfigureAwait(false);
        List<KnowledgeBaseEntity> entities = await query
            .Skip((pagination.Page - 1) * pagination.PageSize)
            .Take(pagination.PageSize)
            .ToListAsync(ct)
            .ConfigureAwait(false);
        List<KnowledgeBase> items = [.. entities.Select(KnowledgeBaseMappingExtensions.ToModel)];

        return new PagedResult<KnowledgeBase>(items, total, pagination);
    }

    private static System.Linq.Expressions.Expression<Func<KnowledgeBaseEntity, object?>> FieldSelector(string field) =>
        field switch
        {
            nameof(KnowledgeBaseEntity.Name) => knowledgeBase => knowledgeBase.Name,
            nameof(KnowledgeBaseEntity.CreatedTime) => knowledgeBase => knowledgeBase.CreatedTime,
            _ => knowledgeBase => knowledgeBase.UpdatedTime,
        };
}