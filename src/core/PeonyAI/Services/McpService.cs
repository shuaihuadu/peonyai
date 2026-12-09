// Copyright (c) ShuaiHua Du. All rights reserved.

namespace PeonyAI.Services;

/// <summary>MCP 配置管理与连接测试服务。</summary>
/// <param name="store">MCP 服务仓储。</param>
/// <param name="manager">MCP 客户端管理器。</param>
public sealed class McpService(IMcpServerRepository store, McpClientManager manager)
{
    /// <inheritdoc cref="IMcpServerRepository.ListMcpServersAsync" />
    public Task<IReadOnlyList<McpServerDefinition>> ListAsync(CancellationToken ct) => store.ListMcpServersAsync(ct);

    /// <summary>创建或保存 MCP 配置。</summary>
    /// <param name="server">服务配置。</param>
    /// <param name="ct">取消令牌。</param>
    /// <returns>保存后的配置。</returns>
    public Task<McpServerDefinition> SaveAsync(McpServerDefinition server, CancellationToken ct)
    {
        McpServerDefinition normalized = string.IsNullOrWhiteSpace(server.Id)
            ? server with { Id = $"mcp-{Guid.CreateVersion7():N}", CreatedAt = DateTimeOffset.UtcNow }
            : server;
        return store.UpsertMcpServerAsync(normalized, ct);
    }

    /// <inheritdoc cref="IMcpServerRepository.DeleteMcpServerAsync" />
    public Task<bool> DeleteAsync(string id, CancellationToken ct) => store.DeleteMcpServerAsync(id, ct);

    /// <summary>测试指定 MCP 连接。</summary>
    /// <param name="id">服务标识。</param>
    /// <param name="ct">取消令牌。</param>
    /// <returns>测试结果；配置不存在时为 null。</returns>
    public async Task<McpTestResult?> TestAsync(string id, CancellationToken ct)
    {
        IReadOnlyList<McpServerDefinition> servers = await store.ListMcpServersAsync(ct).ConfigureAwait(false);
        McpServerDefinition? server = servers.FirstOrDefault(s => string.Equals(s.Id, id, StringComparison.OrdinalIgnoreCase));
        return server is null ? null : await manager.TestServerAsync(server, ct).ConfigureAwait(false);
    }
}
