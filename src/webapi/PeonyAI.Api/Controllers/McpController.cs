// Copyright (c) ShuaiHua Du. All rights reserved.

namespace PeonyAI.Controllers;

/// <summary>MCP 服务管理接口。</summary>
/// <param name="service">MCP 应用服务。</param>
[ApiController]
[Route("api/mcp")]
public sealed class McpController(McpService service) : ControllerBase
{
    /// <summary>列出 MCP 配置。</summary>
    /// <param name="ct">取消令牌。</param>
    /// <returns>配置列表。</returns>
    [HttpGet]
    public async Task<IActionResult> ListAsync(CancellationToken ct) => this.Ok(await service.ListAsync(ct).ConfigureAwait(false));

    /// <summary>创建或保存 MCP 配置。</summary>
    /// <param name="server">服务配置。</param>
    /// <param name="ct">取消令牌。</param>
    /// <returns>保存后的配置。</returns>
    [HttpPost]
    public async Task<IActionResult> SaveAsync([FromBody] McpServerDefinition server, CancellationToken ct) =>
        this.Ok(await service.SaveAsync(server, ct).ConfigureAwait(false));

    /// <summary>删除 MCP 配置。</summary>
    /// <param name="id">服务标识。</param>
    /// <param name="ct">取消令牌。</param>
    /// <returns>删除结果。</returns>
    [HttpDelete("{id}")]
    public async Task<IActionResult> DeleteAsync(string id, CancellationToken ct) =>
        await service.DeleteAsync(id, ct).ConfigureAwait(false) ? this.NoContent() : this.NotFound();

    /// <summary>测试 MCP 连接。</summary>
    /// <param name="id">服务标识。</param>
    /// <param name="ct">取消令牌。</param>
    /// <returns>连接测试结果。</returns>
    [HttpPost("{id}/test")]
    public async Task<IActionResult> TestAsync(string id, CancellationToken ct)
    {
        McpTestResult? result = await service.TestAsync(id, ct).ConfigureAwait(false);
        return result is null ? this.NotFound() : this.Ok(result);
    }
}
