// Copyright (c) ShuaiHua Du. All rights reserved.

namespace PeonyAI.Persistence.EntityFrameworkCore;

/// <summary>按目录路径保存文件夹绑定，更新时保留标识与首次创建时间。</summary>
/// <param name="dbContextFactory">创建独立数据库上下文的工厂。</param>
internal sealed class FolderRepository(IPeonyAIDbContextFactory dbContextFactory) : IFolderRepository
{
    /// <inheritdoc />
    public async Task<IReadOnlyList<FolderInfo>> ListFoldersAsync(CancellationToken cancellationToken = default)
    {
        await using PeonyAIDbContext context = dbContextFactory.Build();
        List<FolderEntity> entities = await context.Set<FolderEntity>().AsNoTracking()
            .OrderByDescending(row => row.UpdatedAt).ToListAsync(cancellationToken).ConfigureAwait(false);
        return entities.Select(ToModel).ToArray();
    }

    /// <inheritdoc />
    public async Task<FolderInfo?> GetFolderAsync(Guid folderId, CancellationToken cancellationToken = default)
    {
        await using PeonyAIDbContext context = dbContextFactory.Build();
        FolderEntity? entity = await context.Set<FolderEntity>().AsNoTracking().SingleOrDefaultAsync(row => row.Id == folderId, cancellationToken).ConfigureAwait(false);
        return entity is null ? null : ToModel(entity);
    }

    /// <inheritdoc />
    public async Task<FolderInfo> UpsertFolderAsync(string path, string name, CancellationToken cancellationToken = default)
    {
        await using PeonyAIDbContext context = dbContextFactory.Build();
        FolderEntity? existing = await context.Set<FolderEntity>().AsTracking().SingleOrDefaultAsync(row => row.Path == path, cancellationToken).ConfigureAwait(false);
        DateTimeOffset now = DateTimeOffset.UtcNow;
        FolderEntity entity = new()
        {
            Id = existing?.Id ?? Guid.CreateVersion7(), Name = name,
            Path = path, CreatedAt = existing?.CreatedAt ?? now, UpdatedAt = now,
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
    public async Task<bool> DeleteFolderAsync(Guid folderId, CancellationToken cancellationToken = default)
    {
        await using PeonyAIDbContext context = dbContextFactory.Build();
        return await context.Set<FolderEntity>().Where(row => row.Id == folderId).ExecuteDeleteAsync(cancellationToken).ConfigureAwait(false) > 0;
    }

    private static FolderInfo ToModel(FolderEntity entity) => new(entity.Id, entity.Name, entity.Path, entity.CreatedAt, entity.UpdatedAt);
}
