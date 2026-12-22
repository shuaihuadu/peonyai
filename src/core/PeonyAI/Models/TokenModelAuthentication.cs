// Copyright (c) ShuaiHua Du. All rights reserved.

namespace PeonyAI;

internal sealed class TokenModelAuthentication(TokenCredential credential) : ModelAuthentication
{
    private static readonly TokenRequestContext tokenContext = new(["https://cognitiveservices.azure.com/.default"]);

    internal static IModelAuthenticationStrategy CreateDefaultAzureStrategy(Func<TokenCredential> createCredential) =>
        new DefaultAzureStrategy(createCredential);

    public override async ValueTask AuthenticateAsync(HttpRequestMessage request, CancellationToken cancellationToken)
    {
        AccessToken token = await credential.GetTokenAsync(tokenContext, cancellationToken).ConfigureAwait(false);
        request.Headers.Authorization = new System.Net.Http.Headers.AuthenticationHeaderValue("Bearer", token.Token);
    }

    private sealed class DefaultAzureStrategy(Func<TokenCredential> createCredential) : IModelAuthenticationStrategy
    {
        private readonly ConcurrentDictionary<string, TokenModelAuthentication> _cache = new(StringComparer.OrdinalIgnoreCase);

        public ModelAuthenticationMethod AuthenticationMethod => ModelAuthenticationMethod.DefaultAzureCredential;

        public ModelAuthentication Resolve(ModelProviderConfig config, string? secret) =>
            this._cache.GetOrAdd(config.Id, _ => new TokenModelAuthentication(createCredential()));

        public void Invalidate(string providerId) => this._cache.TryRemove(providerId, out _);
    }
}
