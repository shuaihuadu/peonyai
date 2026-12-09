// Copyright (c) ShuaiHua Du. All rights reserved.

namespace PeonyAI;

/// <summary>MCP 服务定义仓储契约。</summary>
public interface IMcpServerRepository
{
    /// <summary>列出所有 MCP 服务定义。</summary>
    /// <param name="cancellationToken">取消令牌。</param>
    /// <returns>MCP 服务列表。</returns>
    Task<IReadOnlyList<McpServerDefinition>> ListMcpServersAsync(CancellationToken cancellationToken = default);

    /// <summary>新增或更新 MCP 服务定义。</summary>
    /// <param name="server">MCP 服务定义。</param>
    /// <param name="cancellationToken">取消令牌。</param>
    /// <returns>保存后的定义。</returns>
    Task<McpServerDefinition> UpsertMcpServerAsync(McpServerDefinition server, CancellationToken cancellationToken = default);

    /// <summary>删除指定 MCP 服务。</summary>
    /// <param name="id">服务标识。</param>
    /// <param name="cancellationToken">取消令牌。</param>
    /// <returns>是否删除了记录。</returns>
    Task<bool> DeleteMcpServerAsync(string id, CancellationToken cancellationToken = default);
}
