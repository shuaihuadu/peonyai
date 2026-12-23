// Copyright (c) ShuaiHua Du. All rights reserved.

using System.ComponentModel.DataAnnotations;

namespace PeonyAI.Controllers;

/// <summary>任务管理与事件流接口。</summary>
/// <param name="service">任务服务。</param>
[ApiController]
[Route("api/tasks")]
public sealed class TasksController(TaskService service) : ControllerBase
{
    /// <summary>列出任务。</summary>
    /// <param name="ct">取消令牌。</param>
    /// <returns>任务列表。</returns>
    [HttpGet]
    public async Task<IActionResult> ListAsync(CancellationToken ct) => this.Ok(await service.ListAsync(ct).ConfigureAwait(false));

    /// <summary>按页列出任务。</summary>
    /// <param name="pageNumber">从 1 开始的页码。</param>
    /// <param name="pageSize">每页记录数，最多 100 条。</param>
    /// <param name="ct">取消令牌。</param>
    /// <returns>任务及分页信息。</returns>
    [HttpGet("page")]
    [ProducesResponseType<PagedResult<TaskRecord>>(StatusCodes.Status200OK)]
    [ProducesResponseType(StatusCodes.Status400BadRequest)]
    public async Task<ActionResult<PagedResult<TaskRecord>>> ListPageAsync(
        [FromQuery, Range(1, int.MaxValue)] int pageNumber = 1,
        [FromQuery, Range(1, 100)] int pageSize = 20,
        CancellationToken ct = default) =>
        this.Ok(await service.ListPageAsync(pageNumber, pageSize, ct).ConfigureAwait(false));

    /// <summary>获取任务。</summary>
    /// <param name="id">任务标识。</param>
    /// <param name="ct">取消令牌。</param>
    /// <returns>任务信息。</returns>
    [HttpGet("{id:guid}")]
    public async Task<IActionResult> GetAsync(Guid id, CancellationToken ct)
    {
        TaskRecord? task = await service.GetAsync(id, ct).ConfigureAwait(false);
        return task is null ? this.NotFound() : this.Ok(task);
    }

    /// <summary>
    /// 更新本地对话的标题。
    /// </summary>
    /// <param name="id">任务标识。</param>
    /// <param name="request">新标题。</param>
    /// <param name="cancellationToken">取消令牌。</param>
    /// <returns>更新结果、标题错误或任务不存在响应。</returns>
    [HttpPut("{id:guid}/title")]
    [ProducesResponseType(StatusCodes.Status204NoContent)]
    [ProducesResponseType(StatusCodes.Status400BadRequest)]
    [ProducesResponseType(StatusCodes.Status404NotFound)]
    public async Task<IActionResult> RenameAsync(Guid id, TaskTitleUpdateRequest request, CancellationToken cancellationToken = default) =>
        this.ManagementResponse(await service.RenameAsync(id, request.Title, cancellationToken).ConfigureAwait(false));

    /// <summary>
    /// 置顶或取消置顶本地对话。
    /// </summary>
    /// <param name="id">任务标识。</param>
    /// <param name="request">显式的置顶选择。</param>
    /// <param name="cancellationToken">取消令牌。</param>
    /// <returns>更新结果或任务不存在响应。</returns>
    [HttpPut("{id:guid}/pin")]
    [ProducesResponseType(StatusCodes.Status204NoContent)]
    [ProducesResponseType(StatusCodes.Status400BadRequest)]
    [ProducesResponseType(StatusCodes.Status404NotFound)]
    public async Task<IActionResult> SetPinnedAsync(Guid id, TaskPinUpdateRequest request, CancellationToken cancellationToken = default) =>
        this.ManagementResponse(await service.SetPinnedAsync(id, request.Pinned is true, cancellationToken).ConfigureAwait(false));

    /// <summary>
    /// 删除已停止的本地对话，保留工作目录文件。
    /// </summary>
    /// <param name="id">任务标识。</param>
    /// <param name="cancellationToken">取消令牌。</param>
    /// <returns>删除结果、状态冲突或任务不存在响应。</returns>
    [HttpDelete("{id:guid}")]
    [ProducesResponseType(StatusCodes.Status204NoContent)]
    [ProducesResponseType(StatusCodes.Status404NotFound)]
    [ProducesResponseType(StatusCodes.Status409Conflict)]
    public async Task<IActionResult> DeleteAsync(Guid id, CancellationToken cancellationToken = default) =>
        this.ManagementResponse(await service.DeleteAsync(id, cancellationToken).ConfigureAwait(false));

    /// <summary>
    /// 指定对话的新标题。
    /// </summary>
    /// <param name="Title">新标题。</param>
    public sealed record TaskTitleUpdateRequest(string? Title);

    /// <summary>
    /// 指定对话的置顶状态。
    /// </summary>
    /// <param name="Pinned">为真时置顶，为假时取消置顶。</param>
    public sealed record TaskPinUpdateRequest([Required] bool? Pinned);

    /// <summary>创建并启动任务。</summary>
    /// <param name="request">任务请求。</param>
    /// <param name="ct">取消令牌。</param>
    /// <returns>已接受的任务或请求错误。</returns>
    [HttpPost]
    public async Task<IActionResult> CreateAsync([FromBody] CreateTaskRequest request, CancellationToken ct)
    {
        if (string.IsNullOrWhiteSpace(request.Prompt))
        {
            return this.ErrorResponse(PeonyErrors.PromptRequired);
        }

        OperationResult<TaskRecord> result = await service.CreateAsync(request.FolderId, request.Prompt, request.AgentId,
            request.ExecutionMode, request.ModelProviderId, request.ModelId, request.ContextFiles, ct).ConfigureAwait(false);
        return this.TaskResponse(result);
    }

    /// <summary>继续任务会话。</summary>
    /// <param name="id">任务标识。</param>
    /// <param name="request">消息请求。</param>
    /// <param name="ct">取消令牌。</param>
    /// <returns>已接受的任务或请求错误。</returns>
    [HttpPost("{id:guid}/messages")]
    [ProducesResponseType(StatusCodes.Status409Conflict)]
    public async Task<IActionResult> SendMessageAsync(Guid id, [FromBody] SendTaskMessageRequest request, CancellationToken ct)
    {
        if (string.IsNullOrWhiteSpace(request.Prompt))
        {
            return this.ErrorResponse(PeonyErrors.PromptRequired);
        }

        return this.TaskResponse(await service.SendMessageAsync(id, request.Prompt, request.ContextFiles,
            request.ExpectedWorkspace is not null, request.ExpectedWorkspace?.FolderId, ct).ConfigureAwait(false));
    }

    /// <summary>
    /// 保存任务下一条消息使用的工作文件夹。
    /// </summary>
    /// <param name="id">任务标识。</param>
    /// <param name="request">明确的目录选择。</param>
    /// <param name="cancellationToken">取消令牌。</param>
    /// <returns>更新后的任务或请求错误。</returns>
    [HttpPut("{id:guid}/workspace")]
    [ProducesResponseType<TaskRecord>(StatusCodes.Status200OK)]
    [ProducesResponseType(StatusCodes.Status400BadRequest)]
    [ProducesResponseType(StatusCodes.Status404NotFound)]
    [ProducesResponseType(StatusCodes.Status409Conflict)]
    public async Task<IActionResult> SetWorkspaceAsync(Guid id, [FromBody] SendTaskMessageRequest.WorkspaceSelection request, CancellationToken cancellationToken)
    {
        OperationResult<TaskRecord> result = await service.SetWorkspaceAsync(id, request.FolderId, cancellationToken).ConfigureAwait(false);
        return result.Error is not null ? this.ErrorResponse(result.Error) : result.IsMissing ? this.NotFound() : this.Ok(result.Value);
    }

    /// <summary>为当前任务的最新答复生成一个文本备选。</summary>
    /// <param name="id">任务标识。</param>
    /// <param name="replySeq">目标回复的完成事件序号。</param>
    /// <param name="cancellationToken">取消请求校验的令牌。</param>
    /// <returns>已接受的任务、资源缺失或当前不能重新生成。</returns>
    [HttpPost("{id:guid}/replies/{replySeq:long}/regenerate")]
    [ProducesResponseType<TaskRecord>(StatusCodes.Status202Accepted)]
    [ProducesResponseType(StatusCodes.Status404NotFound)]
    [ProducesResponseType(StatusCodes.Status409Conflict)]
    public async Task<IActionResult> RegenerateReplyAsync(Guid id, long replySeq, CancellationToken cancellationToken) =>
        this.TaskResponse(await service.RegenerateReplyAsync(id, replySeq, cancellationToken).ConfigureAwait(false));

    /// <summary>修改任务中一条已完成回复的本机反馈。</summary>
    /// <param name="id">任务标识。</param>
    /// <param name="replySeq">目标回复的完成事件序号。</param>
    /// <param name="request">明确的反馈状态。</param>
    /// <param name="cancellationToken">取消令牌。</param>
    /// <returns>确认收到反馈，或返回请求错误。</returns>
    [HttpPut("{id:guid}/replies/{replySeq:long}/feedback")]
    [ProducesResponseType(StatusCodes.Status204NoContent)]
    [ProducesResponseType(StatusCodes.Status400BadRequest)]
    [ProducesResponseType(StatusCodes.Status404NotFound)]
    public async Task<IActionResult> SetReplyFeedbackAsync(Guid id, long replySeq, [FromBody] SetReplyFeedbackRequest request, CancellationToken cancellationToken)
    {
        OperationResult<bool> result = await service.SetReplyFeedbackAsync(id, replySeq, request.Feedback, cancellationToken).ConfigureAwait(false);
        return result.Error is not null ? this.ErrorResponse(result.Error) : result.IsMissing ? this.NotFound() : this.NoContent();
    }

    /// <summary>指定回复的新反馈状态。</summary>
    /// <param name="Feedback">可取 like、dislike 或 none；none 清除反馈。</param>
    public sealed record SetReplyFeedbackRequest(string? Feedback);

    /// <summary>取消任务。</summary>
    /// <param name="id">任务标识。</param>
    /// <returns>取消结果。</returns>
    [HttpPost("{id:guid}/cancel")]
    public IActionResult Cancel(Guid id) => service.Cancel(id) ? this.Ok(new { cancelled = true }) : this.NotFound();

    /// <summary>订阅任务 SSE 事件。</summary>
    /// <param name="id">任务标识。</param>
    /// <param name="afterSeq">恢复订阅的序号。</param>
    /// <param name="ct">取消令牌。</param>
    /// <returns>事件流完成任务。</returns>
    [HttpGet("{id:guid}/events")]
    [SkipRestErrorHandling]
    public async Task EventsAsync(Guid id, [FromQuery] long? afterSeq, CancellationToken ct)
    {
        PeonyAI.Api.Http.SseStreamWriter.PrepareHeaders(this.Response);
        await foreach (TaskEventRecord evt in service.SubscribeAsync(id, afterSeq ?? 0, ct).ConfigureAwait(false))
        {
            await PeonyAI.Api.Http.SseStreamWriter.WriteRawEventAsync(
                this.Response,
                evt.EventType,
                evt.PayloadJson,
                evt.Seq.ToString(CultureInfo.InvariantCulture),
                ct).ConfigureAwait(false);
        }
    }

    /// <summary>列出任务产生的成果。</summary>
    /// <param name="id">任务标识。</param>
    /// <param name="ct">取消令牌。</param>
    /// <returns>成果列表或不存在响应。</returns>
    [HttpGet("{id:guid}/artifacts")]
    public async Task<IActionResult> ListArtifactsAsync(Guid id, CancellationToken ct)
    {
        IReadOnlyList<ArtifactInfo>? artifacts = await service.ListArtifactsAsync(id, ct).ConfigureAwait(false);
        return artifacts is null ? this.NotFound() : this.Ok(artifacts);
    }

    /// <summary>读取已登记的任务成果预览或打开路径。</summary>
    /// <param name="id">任务标识。</param>
    /// <param name="artifactId">成果标识。</param>
    /// <param name="preview">是否读取预览。</param>
    /// <param name="ct">取消令牌。</param>
    /// <returns>校验后的文件信息，或不存在响应。</returns>
    [HttpGet("{id:guid}/artifacts/{artifactId}")]
    public async Task<IActionResult> GetArtifactContentAsync(Guid id, string artifactId, [FromQuery] bool preview, CancellationToken ct)
    {
        TaskArtifactContent? content = await service.GetArtifactContentAsync(id, artifactId, preview, ct).ConfigureAwait(false);
        return content is null ? this.NotFound() : this.Ok(content);
    }

    /// <summary>列出任务文件变更。</summary>
    /// <param name="id">任务标识。</param>
    /// <param name="ct">取消令牌。</param>
    /// <returns>文件变更列表。</returns>
    [HttpGet("{id:guid}/changes")]
    public async Task<IActionResult> ListChangesAsync(Guid id, CancellationToken ct) =>
        this.Ok(await service.ListChangesAsync(id, ct).ConfigureAwait(false));

    /// <summary>恢复文件变更，空请求体表示恢复全部。</summary>
    /// <param name="id">任务标识。</param>
    /// <param name="request">可选恢复请求。</param>
    /// <param name="ct">取消令牌。</param>
    /// <returns>恢复数量。</returns>
    [HttpPost("{id:guid}/restore")]
    public async Task<IActionResult> RestoreAsync(Guid id, [FromBody(EmptyBodyBehavior = EmptyBodyBehavior.Allow)] RestoreTaskChangesRequest? request, CancellationToken ct)
    {
        OperationResult<int> result = await service.RestoreAsync(id, request?.ChangeId, ct).ConfigureAwait(false);
        if (result.Error is not null)
        {
            return this.ErrorResponse(result.Error);
        }

        if (result.IsMissing)
        {
            return this.NotFound();
        }

        return this.Ok(new { restored = result.Value });
    }

    private IActionResult ManagementResponse(OperationResult<bool> result) =>
        result.Error is not null ? this.ErrorResponse(result.Error) : result.IsMissing ? this.NotFound() : this.NoContent();

    private IActionResult TaskResponse(OperationResult<TaskRecord> result)
    {
        if (result.Error is not null)
        {
            return this.ErrorResponse(result.Error);
        }

        if (result.IsMissing)
        {
            return this.NotFound();
        }

        return this.Accepted($"/api/tasks/{result.Value!.Id}", result.Value);
    }
}
