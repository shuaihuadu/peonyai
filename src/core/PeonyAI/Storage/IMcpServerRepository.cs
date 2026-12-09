// Copyright (c) ShuaiHua Du. All rights reserved.

namespace PeonyAI.Storage;

/// <summary>MCP 服务定义仓储契约。</summary>
public interface IMcpServerRepository
{
    /// <inheritdoc cref="PeonySqliteStore.ListMcpServersAsync" />
    Task<IReadOnlyList<McpServerDefinition>> ListMcpServersAsync(CancellationToken cancellationToken = default);

    /// <inheritdoc cref="PeonySqliteStore.UpsertMcpServerAsync" />
    Task<McpServerDefinition> UpsertMcpServerAsync(McpServerDefinition server, CancellationToken cancellationToken = default);

    /// <inheritdoc cref="PeonySqliteStore.DeleteMcpServerAsync" />
    Task<bool> DeleteMcpServerAsync(string id, CancellationToken cancellationToken = default);
}
