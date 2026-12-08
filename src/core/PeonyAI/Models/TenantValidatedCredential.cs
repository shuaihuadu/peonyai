// Copyright (c) ShuaiHua Du. All rights reserved.

using Azure.Core;
using Azure.Identity;
using System.Buffers.Text;

namespace PeonyAI.Models;

internal sealed class TenantValidatedCredential(TokenCredential credential, string tenantId) : TokenCredential
{
    public override AccessToken GetToken(TokenRequestContext requestContext, CancellationToken cancellationToken)
        => this.ValidateTenant(credential.GetToken(requestContext, cancellationToken));

    public override async ValueTask<AccessToken> GetTokenAsync(TokenRequestContext requestContext, CancellationToken cancellationToken)
        => this.ValidateTenant(await credential.GetTokenAsync(requestContext, cancellationToken).ConfigureAwait(false));

    private AccessToken ValidateTenant(AccessToken token)
    {
        try
        {
            string[] segments = token.Token.Split('.');
            if (segments.Length == 3)
            {
                using JsonDocument payload = JsonDocument.Parse(Base64Url.DecodeFromChars(segments[1]));
                if (payload.RootElement.TryGetProperty("tid", out JsonElement tenant)
                    && tenant.ValueKind == JsonValueKind.String
                    && Guid.TryParse(tenant.GetString(), out Guid actualTenant)
                    && actualTenant == Guid.Parse(tenantId))
                {
                    return token;
                }
            }
        }
        catch (Exception exception) when (exception is JsonException or FormatException)
        {
        }

        throw new AuthenticationFailedException("Azure CLI token tenant does not match the configured tenant.");
    }
}
