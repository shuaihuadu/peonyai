// Copyright (c) ShuaiHua Du. All rights reserved.

namespace PeonyAI;

/// <summary>模型 Provider 配置与凭据管理。</summary>
/// <param name="store">模型提供方仓储。</param>
/// <param name="secrets">凭据存储。</param>
/// <param name="factory">模型客户端工厂。</param>
public sealed class ModelProviderService(IModelProviderRepository store, IModelSecretStore secrets, ChatClientFactory factory)
{
    /// <inheritdoc cref="IModelProviderRepository.ListModelProvidersAsync" />
    public Task<IReadOnlyList<ModelProviderConfig>> ListAsync(CancellationToken ct) => store.ListModelProvidersAsync(ct);

    /// <summary>创建模型 Provider。</summary>
    /// <param name="config">模型配置。</param>
    /// <param name="ct">取消令牌。</param>
    /// <returns>保存后的配置。</returns>
    public Task<ModelProviderConfig> CreateAsync(ModelProviderConfig config, CancellationToken ct)
    {
        ValidateForSave(config);
        ModelProviderConfig normalized = string.IsNullOrWhiteSpace(config.Id)
            ? config with { Id = $"provider-{Guid.CreateVersion7():N}" }
            : config;
        return store.UpsertModelProviderAsync(normalized, ct);
    }

    /// <summary>更新模型 Provider。</summary>
    /// <param name="id">Provider 标识。</param>
    /// <param name="config">模型配置。</param>
    /// <param name="ct">取消令牌。</param>
    /// <returns>保存后的配置。</returns>
    public async Task<ModelProviderConfig> UpdateAsync(string id, ModelProviderConfig config, CancellationToken ct)
    {
        ValidateForSave(config);
        IReadOnlyList<ModelProviderConfig> providers = await store.ListModelProvidersAsync(ct).ConfigureAwait(false);
        ModelProviderConfig? previous = providers.FirstOrDefault(provider => string.Equals(provider.Id, id, StringComparison.OrdinalIgnoreCase));
        ModelProviderConfig saved = await store.UpsertModelProviderAsync(config with { Id = id }, ct).ConfigureAwait(false);
        if (previous is not null && (previous.AuthenticationMethod != config.AuthenticationMethod
            || previous.TenantId != config.TenantId || previous.ClientId != config.ClientId || previous.SubscriptionId != config.SubscriptionId))
        {
            secrets.SetSecret(id, null);
        }

        factory.InvalidateProvider(id);
        return saved;
    }

    private static void ValidateForSave(ModelProviderConfig config)
    {
        if (ChatClientFactory.GetConfigurationError(config) is { } failure)
        {
            throw new OperationValidationException(failure.Error, failure.Message, nameof(config));
        }
    }

    /// <summary>清除凭据并删除模型 Provider。</summary>
    /// <param name="id">Provider 标识。</param>
    /// <param name="ct">取消令牌。</param>
    /// <returns>是否已删除。</returns>
    public Task<bool> DeleteAsync(string id, CancellationToken ct)
    {
        secrets.SetSecret(id, null);
        factory.InvalidateProvider(id);
        return store.DeleteModelProviderAsync(id, ct);
    }

    /// <summary>设置 Provider 凭据。</summary>
    /// <param name="id">Provider 标识。</param>
    /// <param name="secret">API Key 或客户端密钥。</param>
    /// <returns>是否存在凭据。</returns>
    public bool SetSecret(string id, string? secret)
    {
        secrets.SetSecret(id, secret);
        factory.InvalidateProvider(id);
        return secrets.HasSecret(id);
    }

    /// <summary>测试模型连接。</summary>
    /// <param name="id">Provider 标识。</param>
    /// <param name="ct">取消令牌。</param>
    /// <returns>连接结果；配置不存在时为 null。</returns>
    public async Task<ModelConnectionTestResult?> TestAsync(string id, CancellationToken ct)
    {
        IReadOnlyList<ModelProviderConfig> providers = await store.ListModelProvidersAsync(ct).ConfigureAwait(false);
        ModelProviderConfig? config = providers.FirstOrDefault(p => string.Equals(p.Id, id, StringComparison.OrdinalIgnoreCase));
        if (config is null)
        {
            return null;
        }

        try
        {
            using IChatClient client = factory.CreateClient(config);
            ChatResponse response = await client.GetResponseAsync(
                [new ChatMessage(ChatRole.User, "Reply with OK.")],
                new ChatOptions { MaxOutputTokens = 16 }, ct).ConfigureAwait(false);
            return new ModelConnectionTestResult(true, response.Text ?? "OK");
        }
        catch (OperationCanceledException) when (ct.IsCancellationRequested)
        {
            throw;
        }
        catch (Exception ex)
        {
            string message = ex switch
            {
                CredentialUnavailableException => "Azure CLI credentials are unavailable. Sign in with az login.",
                AuthenticationFailedException => "Authentication failed. Check the configured identity and permissions.",
                ClientResultException { Status: 401 } => "Authentication was rejected. Check the configured credentials.",
                ClientResultException { Status: 403 } => "Access was denied. Check permissions and network restrictions.",
                ClientResultException { Status: 404 } => "Endpoint or model deployment was not found.",
                InvalidOperationException => "A required model setting or credential is missing.",
                _ => "Model connection failed. Check the endpoint, model and authentication settings.",
            };
            return new ModelConnectionTestResult(false, message);
        }
    }
}
