// Copyright (c) ShuaiHua Du. All rights reserved.

namespace PeonyAI.Controllers;

/// <summary>智能体管理接口。</summary>
/// <param name="service">智能体服务。</param>
[ApiController]
[Route("api/agents")]
public sealed class AgentsController(AgentService service) : ControllerBase
{
    /// <summary>获取智能体目录。</summary>
    /// <param name="ct">取消令牌。</param>
    /// <returns>运行时和自定义智能体。</returns>
    [HttpGet]
    public async Task<IActionResult> GetCatalogAsync(CancellationToken ct) =>
        this.Ok(await service.GetCatalogAsync(ct).ConfigureAwait(false));

    /// <summary>安装运行时。</summary>
    /// <param name="id">运行时标识。</param>
    /// <param name="ct">取消令牌。</param>
    /// <returns>安装结果。</returns>
    [HttpPost("{id}/install")]
    public async Task<IActionResult> InstallAsync(string id, CancellationToken ct) =>
        this.Ok(await service.InstallAsync(id, ct).ConfigureAwait(false));

    /// <summary>检查运行时更新。</summary>
    /// <param name="ct">取消令牌。</param>
    /// <returns>更新信息。</returns>
    [HttpGet("updates")]
    public async Task<IActionResult> CheckUpdatesAsync(CancellationToken ct) =>
        this.Ok(await service.CheckUpdatesAsync(ct).ConfigureAwait(false));

    /// <summary>创建自定义智能体。</summary>
    /// <param name="definition">智能体定义。</param>
    /// <param name="ct">取消令牌。</param>
    /// <returns>保存后的智能体或请求错误。</returns>
    [HttpPost("custom")]
    public async Task<IActionResult> CreateCustomAsync([FromBody] CustomAgentDefinition definition, CancellationToken ct)
    {
        if (string.IsNullOrWhiteSpace(definition.Name))
        {
            return this.BadRequest(new { error = "Agent name is required." });
        }

        return this.Ok(await service.CreateCustomAsync(definition, ct).ConfigureAwait(false));
    }

    /// <summary>更新自定义智能体。</summary>
    /// <param name="id">智能体标识。</param>
    /// <param name="definition">智能体定义。</param>
    /// <param name="ct">取消令牌。</param>
    /// <returns>保存后的智能体。</returns>
    [HttpPut("custom/{id}")]
    public async Task<IActionResult> UpdateCustomAsync(string id, [FromBody] CustomAgentDefinition definition, CancellationToken ct) =>
        this.Ok(await service.UpdateCustomAsync(id, definition, ct).ConfigureAwait(false));

    /// <summary>删除自定义智能体。</summary>
    /// <param name="id">智能体标识。</param>
    /// <param name="ct">取消令牌。</param>
    /// <returns>删除结果。</returns>
    [HttpDelete("custom/{id}")]
    public async Task<IActionResult> DeleteCustomAsync(string id, CancellationToken ct) =>
        await service.DeleteCustomAsync(id, ct).ConfigureAwait(false) ? this.NoContent() : this.NotFound();
}
