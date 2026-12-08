// Copyright (c) ShuaiHua Du. All rights reserved.

namespace PeonyAI.Controllers;

/// <summary>本地宿主健康检查接口。</summary>
/// <param name="service">健康信息服务。</param>
[ApiController]
[Route("healthz")]
public sealed class HealthController(HostHealthService service) : ControllerBase
{
    /// <summary>获取宿主健康状态。</summary>
    /// <returns>宿主健康信息。</returns>
    [HttpGet]
    public IActionResult GetHealth() => this.Ok(service.GetHealth());
}
