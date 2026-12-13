// Copyright (c) ShuaiHua Du. All rights reserved.

namespace PeonyAI;

/// <summary>显式无认证策略。</summary>
public sealed class NoneModelAuthenticationStrategy : IModelAuthenticationStrategy
{
    /// <inheritdoc />
    public ModelAuthenticationMethod AuthenticationMethod => ModelAuthenticationMethod.None;
    /// <inheritdoc />
    public ModelAuthentication Resolve(ModelProviderConfig config, string? secret) => new AnonymousAuthentication();

    private sealed class AnonymousAuthentication : ModelAuthentication
    {
        public override ValueTask AuthenticateAsync(HttpRequestMessage request, CancellationToken cancellationToken) => ValueTask.CompletedTask;
    }
}
