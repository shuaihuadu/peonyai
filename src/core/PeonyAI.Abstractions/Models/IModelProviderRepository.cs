// Copyright (c) ShuaiHua Du. All rights reserved.

namespace PeonyAI;

/// <summary>模型提供方配置仓储契约。</summary>
public interface IModelProviderRepository
{
    /// <summary>列出所有模型提供方配置。</summary>
    /// <param name="cancellationToken">取消令牌。</param>
    /// <returns>模型提供方配置列表。</returns>
    Task<IReadOnlyList<ModelProviderConfig>> ListModelProvidersAsync(CancellationToken cancellationToken = default);

    /// <summary>新增或更新模型提供方配置。</summary>
    /// <param name="config">模型提供方配置。</param>
    /// <param name="cancellationToken">取消令牌。</param>
    /// <returns>保存后的配置。</returns>
    Task<ModelProviderConfig> UpsertModelProviderAsync(ModelProviderConfig config, CancellationToken cancellationToken = default);

    /// <summary>删除指定模型提供方配置。</summary>
    /// <param name="providerId">提供方标识。</param>
    /// <param name="cancellationToken">取消令牌。</param>
    /// <returns>是否删除了记录。</returns>
    Task<bool> DeleteModelProviderAsync(string providerId, CancellationToken cancellationToken = default);
}
