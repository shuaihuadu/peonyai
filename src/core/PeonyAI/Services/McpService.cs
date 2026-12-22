// Copyright (c) ShuaiHua Du. All rights reserved.

using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Logging.Abstractions;

namespace PeonyAI;

/// <summary>
/// 管理 MCP 服务配置并测试连接。
/// </summary>
/// <param name="store">MCP 服务仓储。</param>
/// <param name="manager">MCP 客户端管理器。</param>
/// <param name="logger">记录配置变更。</param>
public sealed class McpService(IMcpServerRepository store, McpClientManager manager, ILogger<McpService> logger)
{
    /// <summary>
    /// 创建不输出运行日志的 MCP 配置服务。
    /// </summary>
    /// <param name="store">MCP 服务仓储。</param>
    /// <param name="manager">MCP 客户端管理器。</param>
    public McpService(IMcpServerRepository store, McpClientManager manager)
        : this(store, manager, NullLogger<McpService>.Instance)
    {
    }

    /// <inheritdoc cref="IMcpServerRepository.ListMcpServersAsync" />
    public Task<IReadOnlyList<McpServerDefinition>> ListAsync(CancellationToken ct) => store.ListMcpServersAsync(ct);

    /// <summary>
    /// 保存 MCP 服务配置，不测试连接。
    /// </summary>
    /// <param name="server">服务配置；没有提供标识时生成新标识。</param>
    /// <param name="ct">取消令牌。</param>
    /// <returns>保存后的配置。</returns>
    public Task<McpServerDefinition> SaveAsync(McpServerDefinition server, CancellationToken ct)
    {
        McpServerDefinition normalized = string.IsNullOrWhiteSpace(server.Id)
            ? server with { Id = $"mcp-{Guid.CreateVersion7():N}", CreatedAt = DateTimeOffset.UtcNow }
            : server;
        return this.SaveConfigurationAsync(normalized, ct);
    }

    /// <inheritdoc cref="IMcpServerRepository.DeleteMcpServerAsync" />
    public async Task<bool> DeleteAsync(string id, CancellationToken ct)
    {
        bool deleted = await store.DeleteMcpServerAsync(id, ct).ConfigureAwait(false);
        if (deleted)
        {
            logger.LogInformation("MCP server {ServerId} configuration was deleted.", id);
        }

        return deleted;
    }

    /// <summary>
    /// 测试指定 MCP 服务的连接。
    /// </summary>
    /// <param name="id">服务标识。</param>
    /// <param name="ct">取消令牌。</param>
    /// <returns>测试结果；配置不存在时为 null。</returns>
    public async Task<McpTestResult?> TestAsync(string id, CancellationToken ct)
    {
        IReadOnlyList<McpServerDefinition> servers = await store.ListMcpServersAsync(ct).ConfigureAwait(false);
        McpServerDefinition? server = servers.FirstOrDefault(s => string.Equals(s.Id, id, StringComparison.OrdinalIgnoreCase));
        return server is null ? null : await manager.TestServerAsync(server, ct).ConfigureAwait(false);
    }

    private async Task<McpServerDefinition> SaveConfigurationAsync(McpServerDefinition server, CancellationToken cancellationToken = default)
    {
        McpServerDefinition saved = await store.UpsertMcpServerAsync(server, cancellationToken).ConfigureAwait(false);
        logger.LogInformation("MCP server {ServerId} configuration was saved; enabled: {Enabled}.", saved.Id, saved.Enabled);
        return saved;
    }
}
