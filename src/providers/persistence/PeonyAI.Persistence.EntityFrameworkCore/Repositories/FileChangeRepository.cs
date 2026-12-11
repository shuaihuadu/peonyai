// Copyright (c) ShuaiHua Du. All rights reserved.

namespace PeonyAI.Persistence.EntityFrameworkCore;

/// <summary>保存文件变更与恢复标记，不直接执行文件系统恢复操作。</summary>
/// <param name="dbContextFactory">创建独立数据库上下文的工厂。</param>
internal sealed class FileChangeRepository(IPeonyAIDbContextFactory dbContextFactory) : IFileChangeRepository
{
    /// <inheritdoc />
    public async Task<FileChangeRecord> RecordFileChangeAsync(FileChangeRecord record, CancellationToken cancellationToken = default)
    {
        FileChangeEntity entity = new()
        {
            Id = record.Id, TaskId = record.TaskId, RelativePath = record.RelativePath, ChangeType = record.ChangeType,
            BackupBlobPath = record.BackupBlobPath, DiffPreview = record.DiffPreview, Restored = record.Restored, CreatedAt = record.CreatedAt,
        };
        await using PeonyAIDbContext context = dbContextFactory.Build();
        context.Add(entity);
        await context.SaveChangesAsync(cancellationToken).ConfigureAwait(false);
        return ToModel(entity);
    }

    /// <inheritdoc />
    public async Task<IReadOnlyList<FileChangeRecord>> ListFileChangesAsync(Guid taskId, CancellationToken cancellationToken = default)
    {
        await using PeonyAIDbContext context = dbContextFactory.Build();
        List<FileChangeEntity> entities = await context.Set<FileChangeEntity>().AsNoTracking()
            .Where(row => row.TaskId == taskId).OrderBy(row => row.CreatedAt).ToListAsync(cancellationToken).ConfigureAwait(false);
        return entities.Select(ToModel).ToArray();
    }

    /// <inheritdoc />
    public async Task<bool> MarkFileChangeRestoredAsync(Guid changeId, CancellationToken cancellationToken = default)
    {
        await using PeonyAIDbContext context = dbContextFactory.Build();
        return await context.Set<FileChangeEntity>().Where(row => row.Id == changeId).ExecuteUpdateAsync(update => update.SetProperty(row => row.Restored, true), cancellationToken).ConfigureAwait(false) > 0;
    }

    private static FileChangeRecord ToModel(FileChangeEntity entity) =>
        new(entity.Id, entity.TaskId, entity.RelativePath, entity.ChangeType, entity.BackupBlobPath, entity.DiffPreview, entity.Restored, entity.CreatedAt);
}
