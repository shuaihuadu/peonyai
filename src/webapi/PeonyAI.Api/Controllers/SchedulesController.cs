// Copyright (c) ShuaiHua Du. All rights reserved.

namespace PeonyAI.Controllers;

/// <summary>定时任务与执行记录接口。</summary>
/// <param name="service">计划应用服务。</param>
[ApiController]
[Route("api/schedules")]
public sealed class SchedulesController(ScheduleService service) : ControllerBase
{
    /// <summary>列出计划。</summary>
    /// <param name="ct">取消令牌。</param>
    /// <returns>计划列表。</returns>
    [HttpGet]
    public async Task<IActionResult> ListAsync(CancellationToken ct) => this.Ok(await service.ListAsync(ct).ConfigureAwait(false));

    /// <summary>创建或保存计划。</summary>
    /// <param name="schedule">计划配置。</param>
    /// <param name="ct">取消令牌。</param>
    /// <returns>保存后的计划。</returns>
    [HttpPost]
    public async Task<IActionResult> SaveAsync([FromBody] ScheduleDefinition schedule, CancellationToken ct)
    {
        try
        {
            return this.Ok(await service.SaveAsync(schedule, ct).ConfigureAwait(false));
        }
        catch (OperationValidationException exception)
        {
            return this.ErrorResponse(exception.Error);
        }
    }

    /// <summary>删除计划。</summary>
    /// <param name="id">计划标识。</param>
    /// <param name="ct">取消令牌。</param>
    /// <returns>删除结果。</returns>
    [HttpDelete("{id}")]
    public async Task<IActionResult> DeleteAsync(string id, CancellationToken ct) =>
        await service.DeleteAsync(id, ct).ConfigureAwait(false) ? this.NoContent() : this.NotFound();

    /// <summary>立即执行计划。</summary>
    /// <param name="id">计划标识。</param>
    /// <param name="ct">取消令牌。</param>
    /// <returns>执行记录。</returns>
    [HttpPost("{id}/run")]
    public async Task<IActionResult> RunAsync(string id, CancellationToken ct)
    {
        ScheduleRunRecord? result = await service.RunAsync(id, ct).ConfigureAwait(false);
        return result is null ? this.NotFound() : this.Ok(result);
    }

    /// <summary>列出最近执行记录。</summary>
    /// <param name="ct">取消令牌。</param>
    /// <returns>执行记录列表。</returns>
    [HttpGet("runs")]
    public async Task<IActionResult> ListRunsAsync(CancellationToken ct) => this.Ok(await service.ListRunsAsync(ct).ConfigureAwait(false));

    /// <summary>列出当前实际执行的定时任务。</summary>
    /// <returns>活动执行列表。</returns>
    [HttpGet("runs/active")]
    public IActionResult ListActiveRuns() => this.Ok(service.ListActiveRuns());
}
