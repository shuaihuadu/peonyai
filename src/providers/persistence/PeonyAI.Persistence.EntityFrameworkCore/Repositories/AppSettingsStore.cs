// Copyright (c) ShuaiHua Du. All rights reserved.

namespace PeonyAI.Persistence.EntityFrameworkCore;

/// <summary>按设置键读写序列化后的 JSON 值，不负责敏感凭据存储。</summary>
/// <param name="dbContextFactory">创建独立数据库上下文的工厂。</param>
internal sealed class AppSettingsStore(IPeonyAIDbContextFactory dbContextFactory) : IAppSettingsStore
{
    /// <inheritdoc />
    public async Task<string?> GetSettingAsync(string key, CancellationToken cancellationToken = default)
    {
        await using PeonyAIDbContext context = dbContextFactory.Build();
        AppSettingEntity? entity = await context.Set<AppSettingEntity>().AsNoTracking().SingleOrDefaultAsync(row => row.Key == key, cancellationToken).ConfigureAwait(false);
        return entity?.Value;
    }

    /// <inheritdoc />
    public async Task SetSettingAsync(string key, string valueJson, CancellationToken cancellationToken = default)
    {
        await using PeonyAIDbContext context = dbContextFactory.Build();
        AppSettingEntity? entity = await context.Set<AppSettingEntity>().AsTracking().SingleOrDefaultAsync(row => row.Key == key, cancellationToken).ConfigureAwait(false);
        if (entity is null)
        {
            entity = new AppSettingEntity { Key = key, Value = valueJson };
            context.Add(entity);
        }
        else
        {
            entity.Value = valueJson;
        }

        await context.SaveChangesAsync(cancellationToken).ConfigureAwait(false);
    }
}
