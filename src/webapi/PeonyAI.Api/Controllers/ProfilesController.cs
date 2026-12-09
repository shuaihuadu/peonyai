// Copyright (c) ShuaiHua Du. All rights reserved.

namespace PeonyAI.Controllers;

/// <summary>本地用户身份管理接口。</summary>
/// <param name="service">工作空间服务。</param>
[ApiController]
[Route("api/profiles")]
public sealed class ProfilesController(WorkspaceService service) : ControllerBase
{
    /// <summary>列出本地身份。</summary>
    /// <param name="ct">取消令牌。</param>
    /// <returns>身份列表。</returns>
    [HttpGet]
    public async Task<IActionResult> ListAsync(CancellationToken ct) => this.Ok(await service.ListProfilesAsync(ct).ConfigureAwait(false));

    /// <summary>更新本地身份。</summary>
    /// <param name="id">身份标识。</param>
    /// <param name="profile">身份信息。</param>
    /// <param name="ct">取消令牌。</param>
    /// <returns>保存后的身份。</returns>
    [HttpPut("{id}")]
    public async Task<IActionResult> UpdateAsync(string id, [FromBody] UserProfile profile, CancellationToken ct) =>
        this.Ok(await service.UpdateProfileAsync(id, profile, ct).ConfigureAwait(false));
}
