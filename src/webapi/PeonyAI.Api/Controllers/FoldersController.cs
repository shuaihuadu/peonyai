// Copyright (c) ShuaiHua Du. All rights reserved.

namespace PeonyAI.Controllers;

/// <summary>工作目录管理接口。</summary>
/// <param name="service">工作空间服务。</param>
[ApiController]
[Route("api/folders")]
public sealed class FoldersController(WorkspaceService service) : ControllerBase
{
    /// <summary>列出工作目录。</summary>
    /// <param name="ct">取消令牌。</param>
    /// <returns>目录列表。</returns>
    [HttpGet]
    public async Task<IActionResult> ListAsync(CancellationToken ct) => this.Ok(await service.ListFoldersAsync(ct).ConfigureAwait(false));

    /// <summary>注册工作目录。</summary>
    /// <param name="request">目录请求。</param>
    /// <param name="ct">取消令牌。</param>
    /// <returns>新目录或请求错误。</returns>
    [HttpPost]
    public async Task<IActionResult> CreateAsync([FromBody] CreateFolderRequest request, CancellationToken ct)
    {
        if (string.IsNullOrWhiteSpace(request.Path))
        {
            return this.BadRequest(new { error = "Folder path is required." });
        }

        OperationResult<FolderInfo> result = await service.CreateFolderAsync(request.Path, request.Name, ct).ConfigureAwait(false);
        return result.Error is not null ? this.BadRequest(new { error = result.Error }) : this.Created($"/api/folders/{result.Value!.Id}", result.Value);
    }

    /// <summary>删除工作目录。</summary>
    /// <param name="id">目录标识。</param>
    /// <param name="ct">取消令牌。</param>
    /// <returns>删除结果。</returns>
    [HttpDelete("{id:guid}")]
    public async Task<IActionResult> DeleteAsync(Guid id, CancellationToken ct) =>
        await service.DeleteFolderAsync(id, ct).ConfigureAwait(false) ? this.NoContent() : this.NotFound();

    /// <summary>列出工作目录顶层文件。</summary>
    /// <param name="id">目录标识。</param>
    /// <param name="ct">取消令牌。</param>
    /// <returns>文件名列表。</returns>
    [HttpGet("{id:guid}/files")]
    public async Task<IActionResult> ListFilesAsync(Guid id, CancellationToken ct)
    {
        IReadOnlyList<string>? files = await service.ListFilesAsync(id, ct).ConfigureAwait(false);
        return files is null ? this.NotFound() : this.Ok(files);
    }
}
