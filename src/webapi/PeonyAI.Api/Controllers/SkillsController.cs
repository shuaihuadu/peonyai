// Copyright (c) ShuaiHua Du. All rights reserved.

namespace PeonyAI.Controllers;

/// <summary>技能扫描、开关和路径管理接口。</summary>
/// <param name="service">技能服务。</param>
[ApiController]
[Route("api/skills")]
public sealed class SkillsController(SkillService service) : ControllerBase
{
    /// <summary>扫描技能列表。</summary>
    /// <param name="ct">取消令牌。</param>
    /// <returns>技能列表。</returns>
    [HttpGet]
    public async Task<IActionResult> ListAsync(CancellationToken ct) => this.Ok(await service.ScanAsync(ct).ConfigureAwait(false));

    /// <summary>重新扫描技能列表。</summary>
    /// <param name="ct">取消令牌。</param>
    /// <returns>技能列表。</returns>
    [HttpPost("rescan")]
    public async Task<IActionResult> RescanAsync(CancellationToken ct) => this.Ok(await service.ScanAsync(ct).ConfigureAwait(false));

    /// <summary>设置技能开关。</summary>
    /// <param name="id">技能标识。</param>
    /// <param name="request">开关请求。</param>
    /// <param name="ct">取消令牌。</param>
    /// <returns>更新结果。</returns>
    [HttpPatch("{id}")]
    public async Task<IActionResult> SetEnabledAsync(string id, [FromBody] ToggleEnabledRequest request, CancellationToken ct)
    {
        await service.SetEnabledAsync(id, request.Enabled, ct).ConfigureAwait(false);
        return this.NoContent();
    }

    /// <summary>列出技能路径。</summary>
    /// <param name="ct">取消令牌。</param>
    /// <returns>路径列表。</returns>
    [HttpGet("paths")]
    public async Task<IActionResult> ListPathsAsync(CancellationToken ct) => this.Ok(await service.ListPathsAsync(ct).ConfigureAwait(false));

    /// <summary>添加技能路径。</summary>
    /// <param name="request">路径请求。</param>
    /// <param name="ct">取消令牌。</param>
    /// <returns>保存后的路径。</returns>
    [HttpPost("paths")]
    public async Task<IActionResult> AddPathAsync([FromBody] AddSkillPathRequest request, CancellationToken ct)
    {
        if (string.IsNullOrWhiteSpace(request.Path))
        {
            return this.BadRequest(new { error = "Skill path is required." });
        }

        return this.Ok(await service.AddPathAsync(request.Path, ct).ConfigureAwait(false));
    }

    /// <summary>设置技能路径开关。</summary>
    /// <param name="id">路径标识。</param>
    /// <param name="request">开关请求。</param>
    /// <param name="ct">取消令牌。</param>
    /// <returns>更新结果。</returns>
    [HttpPatch("paths/{id}")]
    public async Task<IActionResult> SetPathEnabledAsync(string id, [FromBody] ToggleEnabledRequest request, CancellationToken ct) =>
        await service.SetPathEnabledAsync(id, request.Enabled, ct).ConfigureAwait(false) ? this.NoContent() : this.NotFound();

    /// <summary>删除技能路径。</summary>
    /// <param name="id">路径标识。</param>
    /// <param name="ct">取消令牌。</param>
    /// <returns>删除结果。</returns>
    [HttpDelete("paths/{id}")]
    public async Task<IActionResult> DeletePathAsync(string id, CancellationToken ct) =>
        await service.DeletePathAsync(id, ct).ConfigureAwait(false) ? this.NoContent() : this.NotFound();
}
