// Copyright (c) ShuaiHua Du. All rights reserved.

using ModelContextProtocol.Client;

namespace PeonyAI;

internal sealed class PeonyMcpToolSession : IAsyncDisposable
{
    internal List<McpClient> Clients { get; } = [];

    public async ValueTask DisposeAsync()
    {
        foreach (McpClient client in this.Clients)
        {
            await client.DisposeAsync().ConfigureAwait(false);
        }
    }
}
