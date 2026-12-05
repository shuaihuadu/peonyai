// Copyright (c) ShuaiHua Du. All rights reserved.

using PeonyAI.WebApi.KnowledgeBase;

namespace PeonyAI.WebApi.Controllers;

/// <summary>
/// 提供独立知识库文档上传、状态查询和删除 API。
/// </summary>
[Route("api/knowledge-bases/{knowledgeBaseId:guid}/documents")]
[Authorize(Policy = AuthorizationPolicies.RequireAuthenticatedUser)]
public sealed class KnowledgeBaseDocumentsController(IKnowledgeBaseDocumentService documentService) : PeonyAIControllerBase
{
    private const long MaxRequestSizeBytes = 51 * 1024 * 1024;

    /// <summary>上传知识库文档并启动异步解析。</summary>
    /// <param name="knowledgeBaseId">目标知识库标识。</param>
    /// <param name="file">待上传文档。</param>
    /// <param name="cancellationToken">取消令牌。</param>
    /// <returns>处于待解析状态的文档。</returns>
    [HttpPost]
    [Consumes("multipart/form-data")]
    [RequestSizeLimit(MaxRequestSizeBytes)]
    [ProducesResponseType<KnowledgeBaseDocumentResponse>(StatusCodes.Status201Created)]
    public async Task<ActionResult<KnowledgeBaseDocumentResponse>> UploadAsync(
        Guid knowledgeBaseId,
        IFormFile file,
        CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(file);
        await using Stream content = file.OpenReadStream();
        KnowledgeBaseDocument document = await documentService.UploadDocumentAsync(
            knowledgeBaseId,
            this.GetRequiredUserId(),
            this.GetRequiredIsAdmin(),
            file.FileName,
            file.ContentType,
            file.Length,
            content,
            cancellationToken).ConfigureAwait(false);
        KnowledgeBaseDocumentResponse response = KnowledgeBaseDocumentResponse.FromModel(document);

        return this.Created($"/api/knowledge-bases/{knowledgeBaseId}/documents/{document.Id}", response);
    }

    /// <summary>获取指定知识库的文档及解析状态。</summary>
    /// <param name="knowledgeBaseId">目标知识库标识。</param>
    /// <param name="cancellationToken">取消令牌。</param>
    /// <returns>按创建时间倒序排列的文档。</returns>
    [HttpGet]
    [ProducesResponseType<IReadOnlyList<KnowledgeBaseDocumentResponse>>(StatusCodes.Status200OK)]
    public async Task<ActionResult<IReadOnlyList<KnowledgeBaseDocumentResponse>>> ListAsync(
        Guid knowledgeBaseId,
        CancellationToken cancellationToken)
    {
        IReadOnlyList<KnowledgeBaseDocument> documents = await documentService
            .ListDocumentsAsync(knowledgeBaseId, cancellationToken)
            .ConfigureAwait(false);
        IReadOnlyList<KnowledgeBaseDocumentResponse> response = [.. documents.Select(KnowledgeBaseDocumentResponse.FromModel)];

        return this.Ok(response);
    }

    /// <summary>删除知识库文档及其存储对象。</summary>
    /// <param name="knowledgeBaseId">目标知识库标识。</param>
    /// <param name="documentId">文档标识。</param>
    /// <param name="cancellationToken">取消令牌。</param>
    /// <returns>无内容响应。</returns>
    [HttpDelete("{documentId:guid}")]
    [ProducesResponseType(StatusCodes.Status204NoContent)]
    [ProducesResponseType(StatusCodes.Status404NotFound)]
    public async Task<IActionResult> DeleteAsync(
        Guid knowledgeBaseId,
        Guid documentId,
        CancellationToken cancellationToken)
    {
        bool deleted = await documentService
            .DeleteDocumentAsync(
                knowledgeBaseId,
                documentId,
                this.GetRequiredUserId(),
                this.GetRequiredIsAdmin(),
                cancellationToken)
            .ConfigureAwait(false);

        return deleted ? this.NoContent() : this.NotFound();
    }
}