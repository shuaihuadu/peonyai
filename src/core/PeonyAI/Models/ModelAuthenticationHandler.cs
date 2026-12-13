// Copyright (c) ShuaiHua Du. All rights reserved.

namespace PeonyAI;

internal sealed class ModelAuthenticationHandler(HttpClient sender, Uri endpoint, ModelAuthentication authentication) : HttpMessageHandler
{
    protected override async Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken cancellationToken)
    {
        if (request.RequestUri is not { } uri || uri.Scheme != endpoint.Scheme || uri.Authority != endpoint.Authority)
        {
            throw new InvalidOperationException("Model authentication cannot be forwarded to another endpoint.");
        }

        using HttpRequestMessage forwarded = new(request.Method, uri)
        {
            Content = request.Content,
            Version = request.Version,
            VersionPolicy = request.VersionPolicy,
        };
        foreach (KeyValuePair<string, IEnumerable<string>> header in request.Headers)
        {
            if (header.Key.Equals("Authorization", StringComparison.OrdinalIgnoreCase)
                || header.Key.Equals("api-key", StringComparison.OrdinalIgnoreCase)
                || header.Key.Equals("x-api-key", StringComparison.OrdinalIgnoreCase)
                || header.Key.Equals("x-goog-api-key", StringComparison.OrdinalIgnoreCase))
            {
                continue;
            }

            forwarded.Headers.TryAddWithoutValidation(header.Key, header.Value);
        }

        foreach (KeyValuePair<string, object?> option in request.Options)
        {
            forwarded.Options.Set(new HttpRequestOptionsKey<object?>(option.Key), option.Value);
        }

        try
        {
            await authentication.AuthenticateAsync(forwarded, cancellationToken).ConfigureAwait(false);
            HttpResponseMessage response = await sender.SendAsync(forwarded, HttpCompletionOption.ResponseHeadersRead, cancellationToken).ConfigureAwait(false);
            response.RequestMessage = request;
            return response;
        }
        finally { forwarded.Content = null; }
    }

    protected override void Dispose(bool disposing)
    {
        if (disposing) { sender.Dispose(); }
        base.Dispose(disposing);
    }
}
