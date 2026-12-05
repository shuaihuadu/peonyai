// Copyright (c) ShuaiHua Du. All rights reserved.

namespace PeonyAI;

/// <summary>
/// 提供独立知识库浏览和维护的默认业务实现。
/// </summary>
internal sealed class KnowledgeBaseService(IPersistenceProvider persistence) : IKnowledgeBaseService
{
    private readonly IKnowledgeBaseRepository _knowledgeBases = persistence.GetRepository<IKnowledgeBaseRepository>();

    /// <inheritdoc />
    public async Task<IReadOnlyList<KnowledgeBase>> ListKnowledgeBasesAsync(CancellationToken ct = default) =>
        await PaginationHelper.CollectAllAsync(
            (pagination, innerCt) => this._knowledgeBases.ListKnowledgeBases(
                pagination,
                new SortOrder("UpdatedTime", SortDirection.Descending),
                innerCt),
            ct).ConfigureAwait(false);

    /// <inheritdoc />
    public async Task<KnowledgeBase> GetKnowledgeBaseAsync(Guid knowledgeBaseId, CancellationToken ct = default) =>
        await this._knowledgeBases.GetKnowledgeBase(knowledgeBaseId, ct).ConfigureAwait(false);

    /// <inheritdoc />
    public async Task<KnowledgeBase> CreateKnowledgeBaseAsync(
        KnowledgeBaseCreateRequest request,
        Guid ownerUserId,
        CancellationToken ct = default)
    {
        ArgumentNullException.ThrowIfNull(request);
        ValidateFields(request.Name, request.Description);
        if (ownerUserId == Guid.Empty)
        {
            throw new ArgumentException("OwnerUserId must not be empty.", nameof(ownerUserId));
        }

        DateTimeOffset now = DateTimeOffset.UtcNow;
        KnowledgeBase knowledgeBase = new()
        {
            Id = Guid.CreateVersion7(),
            OwnerUserId = ownerUserId,
            Name = request.Name.Trim(),
            Description = request.Description.Trim(),
            CreatedTime = now,
            UpdatedTime = now,
        };

        return await persistence.ExecuteInTransactionAsync(
            innerCt => this._knowledgeBases.AddKnowledgeBase(knowledgeBase, innerCt),
            ct).ConfigureAwait(false);
    }

    /// <inheritdoc />
    public async Task<KnowledgeBase> UpdateKnowledgeBaseAsync(
        Guid knowledgeBaseId,
        KnowledgeBaseUpdateRequest request,
        Guid actorUserId,
        bool actorIsAdmin,
        CancellationToken ct = default)
    {
        ArgumentNullException.ThrowIfNull(request);
        ValidateFields(request.Name, request.Description);
        KnowledgeBase knowledgeBase = await this._knowledgeBases.GetKnowledgeBase(knowledgeBaseId, ct).ConfigureAwait(false);
        ValidateManagementPermission(knowledgeBase, actorUserId, actorIsAdmin);
        KnowledgeBase updated = knowledgeBase with
        {
            Name = request.Name.Trim(),
            Description = request.Description.Trim(),
            UpdatedTime = DateTimeOffset.UtcNow,
        };

        return await persistence.ExecuteInTransactionAsync(
            innerCt => this._knowledgeBases.UpdateKnowledgeBase(updated, innerCt),
            ct).ConfigureAwait(false);
    }

    /// <inheritdoc />
    public async Task<bool> DeleteKnowledgeBaseAsync(
        Guid knowledgeBaseId,
        Guid actorUserId,
        bool actorIsAdmin,
        CancellationToken ct = default) =>
        await persistence.ExecuteInTransactionAsync(async innerCt =>
        {
            KnowledgeBase knowledgeBase = await this._knowledgeBases.GetKnowledgeBase(knowledgeBaseId, innerCt).ConfigureAwait(false);
            ValidateManagementPermission(knowledgeBase, actorUserId, actorIsAdmin);
            return await this._knowledgeBases.DeleteKnowledgeBase(knowledgeBaseId, innerCt).ConfigureAwait(false);
        }, ct).ConfigureAwait(false);

    private static void ValidateFields(string name, string description)
    {
        if (string.IsNullOrWhiteSpace(name) || name.Trim().Length > 100)
        {
            throw new ArgumentException("Name must be between 1 and 100 characters.", nameof(name));
        }

        if (description is null || description.Trim().Length > 500)
        {
            throw new ArgumentException("Description must not exceed 500 characters.", nameof(description));
        }
    }

    private static void ValidateManagementPermission(
        KnowledgeBase knowledgeBase,
        Guid actorUserId,
        bool actorIsAdmin)
    {
        if (!actorIsAdmin && knowledgeBase.OwnerUserId != actorUserId)
        {
            throw new UnauthorizedAccessException(
                $"User '{actorUserId}' cannot manage knowledge base '{knowledgeBase.Id}'.");
        }
    }
}