// Copyright (c) ShuaiHua Du. All rights reserved.

namespace PeonyAI;

/// <summary>使用显式服务主体凭据，保留 SDK 的令牌缓存与刷新。</summary>
public sealed class ClientSecretModelAuthenticationStrategy : IModelAuthenticationStrategy
{
    private readonly ConcurrentDictionary<string, (ModelProviderConfig Config, string Secret, ModelAuthentication Authentication)> _cache = new(StringComparer.OrdinalIgnoreCase);

    /// <inheritdoc />
    public ModelAuthenticationMethod AuthenticationMethod => ModelAuthenticationMethod.ClientSecret;
    /// <inheritdoc />
    public ModelAuthentication Resolve(ModelProviderConfig config, string? secret)
    {
        if (string.IsNullOrWhiteSpace(secret))
        {
            throw new InvalidOperationException("Entra client secret is required.");
        }

        return this._cache.AddOrUpdate(config.Id,
            _ => (config, secret, CreateAuthentication(config, secret)),
            (_, cached) => cached.Config == config && cached.Secret == secret ? cached : (config, secret, CreateAuthentication(config, secret))).Authentication;
    }
    /// <inheritdoc />
    public void Invalidate(string providerId) => this._cache.TryRemove(providerId, out _);

    private static TokenModelAuthentication CreateAuthentication(ModelProviderConfig config, string secret) =>
        new(new ClientSecretCredential(config.TenantId, config.ClientId, secret));
}
