// Copyright (c) ShuaiHua Du. All rights reserved.

namespace PeonyAI;

internal sealed class TokenModelAuthentication(TokenCredential credential) : ModelAuthentication
{
    private static readonly TokenRequestContext tokenContext = new(["https://cognitiveservices.azure.com/.default"]);

    public override async ValueTask AuthenticateAsync(HttpRequestMessage request, CancellationToken cancellationToken)
    {
        AccessToken token = await credential.GetTokenAsync(tokenContext, cancellationToken).ConfigureAwait(false);
        request.Headers.Authorization = new System.Net.Http.Headers.AuthenticationHeaderValue("Bearer", token.Token);
    }
}
