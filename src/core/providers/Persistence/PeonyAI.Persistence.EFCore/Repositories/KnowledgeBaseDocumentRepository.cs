// Copyright (c) ShuaiHua Du. All rights reserved.

using PeonyAI.Persistence.EFCore.Mapping;

namespace PeonyAI.Persistence.EFCore.Repositories;

internal sealed class KnowledgeBaseDocumentRepository(PeonyAIDbContext db) : IKnowledgeBaseDocumentRepository
{
    public async Task<KnowledgeBaseDocument> AddDocument(KnowledgeBaseDocument document, CancellationToken ct = default)
    {
        ArgumentNullException.ThrowIfNull(document);
        KnowledgeBaseDocumentEntity entity = document.ToEntity();
        _ = await db.Set<KnowledgeBaseDocumentEntity>().AddAsync(entity, ct).ConfigureAwait(false);
        _ = await db.SaveChangesAsync(ct).ConfigureAwait(false);
        return entity.ToModel();
    }

    public async Task<KnowledgeBaseDocument> GetDocument(Guid documentId, CancellationToken ct = default)
    {
        KnowledgeBaseDocumentEntity? entity = await db.Set<KnowledgeBaseDocumentEntity>()
            .AsNoTracking()
            .FirstOrDefaultAsync(document => document.Id == documentId, ct)
            .ConfigureAwait(false);
        return entity?.ToModel() ?? throw new KeyNotFoundException($"Knowledge base document not found: id={documentId}");
    }

    public async Task<IReadOnlyList<KnowledgeBaseDocument>> ListDocumentsByKnowledgeBase(
        Guid knowledgeBaseId,
        CancellationToken ct = default)
    {
        List<KnowledgeBaseDocumentEntity> entities = await db.Set<KnowledgeBaseDocumentEntity>()
            .AsNoTracking()
            .Where(document => document.KnowledgeBaseId == knowledgeBaseId)
            .OrderByDescending(document => document.CreatedTime)
            .ToListAsync(ct)
            .ConfigureAwait(false);
        return [.. entities.Select(KnowledgeBaseDocumentMappingExtensions.ToModel)];
    }

    public async Task<bool> UpdateDocument(KnowledgeBaseDocument document, CancellationToken ct = default)
    {
        ArgumentNullException.ThrowIfNull(document);
        KnowledgeBaseDocumentEntity updatedEntity = document.ToEntity();
        KnowledgeBaseDocumentEntity? trackedEntity = db.Set<KnowledgeBaseDocumentEntity>()
            .Local
            .FirstOrDefault(entity => entity.Id == document.Id);
        KnowledgeBaseDocumentEntity entityToUpdate;

        if (trackedEntity is null)
        {
            db.Set<KnowledgeBaseDocumentEntity>().Attach(updatedEntity);
            db.Entry(updatedEntity).State = EntityState.Modified;
            entityToUpdate = updatedEntity;
        }
        else
        {
            db.Entry(trackedEntity).CurrentValues.SetValues(updatedEntity);
            entityToUpdate = trackedEntity;
        }

        try
        {
            int updated = await db.SaveChangesAsync(ct).ConfigureAwait(false);
            return updated == 1;
        }
        catch (DbUpdateConcurrencyException)
        {
            db.Entry(entityToUpdate).State = EntityState.Detached;
            return false;
        }
    }

    public async Task<bool> DeleteDocument(Guid documentId, CancellationToken ct = default)
    {
        int deleted = await db.Set<KnowledgeBaseDocumentEntity>()
            .Where(document => document.Id == documentId)
            .ExecuteDeleteAsync(ct)
            .ConfigureAwait(false);
        return deleted == 1;
    }
}
