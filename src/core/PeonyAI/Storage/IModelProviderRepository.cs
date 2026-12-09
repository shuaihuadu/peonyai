// Copyright (c) ShuaiHua Du. All rights reserved.

namespace PeonyAI.Storage;

/// <summary>模型提供方配置仓储契约。</summary>
public interface IModelProviderRepository
{
    /// <inheritdoc cref="PeonySqliteStore.ListModelProvidersAsync" />
    Task<IReadOnlyList<ModelProviderConfig>> ListModelProvidersAsync(CancellationToken cancellationToken = default);

    /// <inheritdoc cref="PeonySqliteStore.UpsertModelProviderAsync" />
    Task<ModelProviderConfig> UpsertModelProviderAsync(ModelProviderConfig config, CancellationToken cancellationToken = default);

    /// <inheritdoc cref="PeonySqliteStore.DeleteModelProviderAsync" />
    Task<bool> DeleteModelProviderAsync(string providerId, CancellationToken cancellationToken = default);
}
