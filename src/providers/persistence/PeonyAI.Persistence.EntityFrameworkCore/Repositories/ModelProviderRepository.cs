// Copyright (c) ShuaiHua Du. All rights reserved.

namespace PeonyAI.Persistence.EntityFrameworkCore;

/// <summary>保存模型提供方的非敏感连接配置，并映射为领域配置记录。</summary>
/// <param name="dbContextFactory">创建独立数据库上下文的工厂。</param>
internal sealed class ModelProviderRepository(IPeonyAIDbContextFactory dbContextFactory) : IModelProviderRepository
{
    /// <inheritdoc />
    public async Task<IReadOnlyList<ModelProviderConfig>> ListModelProvidersAsync(CancellationToken cancellationToken = default)
    {
        await using PeonyAIDbContext context = dbContextFactory.Build();
        List<ModelProviderEntity> entities = await context.Set<ModelProviderEntity>().AsNoTracking()
            .OrderByDescending(row => row.UpdatedAt).ToListAsync(cancellationToken).ConfigureAwait(false);
        return entities.Select(ToModel).ToArray();
    }

    /// <inheritdoc />
    public async Task<ModelProviderConfig> UpsertModelProviderAsync(ModelProviderConfig config, CancellationToken cancellationToken = default)
    {
        await using PeonyAIDbContext context = dbContextFactory.Build();
        ModelProviderEntity? existing = await context.Set<ModelProviderEntity>().AsTracking().SingleOrDefaultAsync(row => row.Id == config.Id, cancellationToken).ConfigureAwait(false);
        ModelProviderEntity entity = new()
        {
            Id = config.Id, Name = config.Name, ApiFormat = config.ApiFormat, BaseUrl = config.BaseUrl, DefaultModel = config.DefaultModel,
            Enabled = config.Enabled, UpdatedAt = DateTimeOffset.UtcNow, AuthenticationMethod = config.AuthenticationMethod, EndpointType = config.EndpointType,
            TenantId = config.TenantId, SubscriptionId = config.SubscriptionId, ClientId = config.ClientId,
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
    public async Task<bool> DeleteModelProviderAsync(string providerId, CancellationToken cancellationToken = default)
    {
        await using PeonyAIDbContext context = dbContextFactory.Build();
        return await context.Set<ModelProviderEntity>().Where(row => row.Id == providerId).ExecuteDeleteAsync(cancellationToken).ConfigureAwait(false) > 0;
    }

    private static ModelProviderConfig ToModel(ModelProviderEntity entity) =>
        new(entity.Id, entity.Name, entity.ApiFormat, entity.BaseUrl, entity.DefaultModel, entity.Enabled, entity.UpdatedAt)
        {
            EndpointType = entity.EndpointType, AuthenticationMethod = entity.AuthenticationMethod, TenantId = entity.TenantId,
            SubscriptionId = entity.SubscriptionId, ClientId = entity.ClientId,
        };
}
