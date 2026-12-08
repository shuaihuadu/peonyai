// Copyright (c) ShuaiHua Du. All rights reserved.

namespace PeonyAI.Controllers;

/// <summary>工作空间与运行环境设置接口。</summary>
/// <param name="service">工作空间服务。</param>
/// <param name="environments">运行环境服务。</param>
[ApiController]
[Route("api/settings")]
public sealed class SettingsController(WorkspaceService service, RuntimeEnvironmentService environments) : ControllerBase
{
    /// <summary>获取默认工作空间。</summary>
    /// <param name="ct">取消令牌。</param>
    /// <returns>默认工作空间信息。</returns>
    [HttpGet("workspace")]
    public async Task<IActionResult> GetWorkspaceAsync(CancellationToken ct) =>
        this.WorkspaceResponse(await service.GetDefaultWorkspaceAsync(ct).ConfigureAwait(false));

    /// <summary>保存默认工作空间。</summary>
    /// <param name="request">目录请求。</param>
    /// <param name="ct">取消令牌。</param>
    /// <returns>默认工作空间或请求错误。</returns>
    [HttpPut("workspace")]
    public async Task<IActionResult> SetWorkspaceAsync([FromBody] SetDefaultWorkspaceRequest request, CancellationToken ct)
    {
        OperationResult<FolderInfo> result = await service.SetDefaultWorkspaceAsync(request.Path, ct).ConfigureAwait(false);
        return result.Error is not null ? this.BadRequest(new { error = result.Error }) : this.WorkspaceResponse(result.Value);
    }

    /// <summary>检测运行环境。</summary>
    /// <param name="ct">取消令牌。</param>
    /// <returns>运行环境状态。</returns>
    [HttpGet("environments")]
    public async Task<IActionResult> GetEnvironmentsAsync(CancellationToken ct) =>
        this.Ok(await environments.DetectAllAsync(ct).ConfigureAwait(false));

    /// <summary>设置运行时路径。</summary>
    /// <param name="id">运行时标识。</param>
    /// <param name="request">路径请求。</param>
    /// <param name="ct">取消令牌。</param>
    /// <returns>更新后的状态。</returns>
    [HttpPut("environments/{id}")]
    public async Task<IActionResult> SetEnvironmentAsync(string id, [FromBody] SetRuntimePathRequest request, CancellationToken ct)
    {
        RuntimeEnvironmentStatus? updated = await environments.SetCustomPathAsync(id, request.Path, ct).ConfigureAwait(false);
        return updated is null ? this.NotFound() : this.Ok(updated);
    }

    /// <summary>安装运行环境。</summary>
    /// <param name="id">运行时标识。</param>
    /// <param name="ct">取消令牌。</param>
    /// <returns>安装结果。</returns>
    [HttpPost("environments/{id}/install")]
    public async Task<IActionResult> InstallEnvironmentAsync(string id, CancellationToken ct) =>
        this.Ok(await environments.InstallAsync(id, ct).ConfigureAwait(false));

    private OkObjectResult WorkspaceResponse(FolderInfo? folder) =>
        this.Ok(new { defaultFolderId = folder?.Id, defaultFolderPath = folder?.Path, defaultFolderName = folder?.Name });
}
