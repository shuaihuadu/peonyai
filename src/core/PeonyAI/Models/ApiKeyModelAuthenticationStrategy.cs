// Copyright (c) ShuaiHua Du. All rights reserved.

namespace PeonyAI;

/// <summary>获取 API Key，并按端点规则应用请求认证。</summary>
public sealed class ApiKeyModelAuthenticationStrategy : IModelAuthenticationStrategy
{
    /// <inheritdoc />
    public ModelAuthenticationMethod AuthenticationMethod => ModelAuthenticationMethod.ApiKey;
    /// <inheritdoc />
    public ModelAuthentication Resolve(ModelProviderConfig config, string? secret)
    {
        if (string.IsNullOrWhiteSpace(secret))
        {
            throw new InvalidOperationException("API key is required. Select None explicitly for an unauthenticated custom endpoint.");
        }

        return new KeyAuthentication(secret, ModelConnectionResolver.GetApiKeyHeader(config));
    }

    private sealed class KeyAuthentication(string key, string header) : ModelAuthentication
    {
        public override string ApiKey => key;
        public override ValueTask AuthenticateAsync(HttpRequestMessage request, CancellationToken cancellationToken)
        {
            request.Headers.TryAddWithoutValidation(header, header == "Authorization" ? $"Bearer {key}" : key);
            return ValueTask.CompletedTask;
        }
    }
}
