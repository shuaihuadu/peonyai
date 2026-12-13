// Copyright (c) ShuaiHua Du. All rights reserved.

namespace PeonyAI;

/// <summary>复用显式 Azure CLI 登录与租户校验。</summary>
public sealed class AzureCliModelAuthenticationStrategy : IModelAuthenticationStrategy
{
    private readonly ConcurrentDictionary<string, (ModelProviderConfig Config, ModelAuthentication Authentication)> _cache = new(StringComparer.OrdinalIgnoreCase);

    /// <inheritdoc />
    public ModelAuthenticationMethod AuthenticationMethod => ModelAuthenticationMethod.AzureCli;
    /// <inheritdoc />
    public ModelAuthentication Resolve(ModelProviderConfig config, string? secret) => this._cache.AddOrUpdate(config.Id,
        _ => (config, CreateAuthentication(config)),
        (_, cached) => cached.Config == config ? cached : (config, CreateAuthentication(config))).Authentication;
    /// <inheritdoc />
    public void Invalidate(string providerId) => this._cache.TryRemove(providerId, out _);

    private static TokenModelAuthentication CreateAuthentication(ModelProviderConfig config)
    {
        AzureCliCredential credential = new(new AzureCliCredentialOptions
        {
            Subscription = config.SubscriptionId,
            TenantId = config.SubscriptionId is null ? config.TenantId : null,
        });
        TokenCredential effective = config.SubscriptionId is not null && config.TenantId is not null
            ? new TenantValidatedCredential(credential, config.TenantId) : credential;
        return new TokenModelAuthentication(effective);
    }
}
