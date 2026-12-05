// Copyright (c) ShuaiHua Du. All rights reserved.

using PeonyAI.WebApi.KnowledgeBase;

namespace PeonyAI.WebApi.Controllers;

/// <summary>
/// 提供独立知识库的浏览和维护 API。
/// </summary>
[Route("api/knowledge-bases")]
[Authorize(Policy = AuthorizationPolicies.RequireAuthenticatedUser)]
public sealed class KnowledgeBasesController(IKnowledgeBaseService knowledgeBaseService) : PeonyAIControllerBase
{
    /// <summary>获取全部可引用的知识库。</summary>
    /// <param name="cancellationToken">取消令牌。</param>
    /// <returns>知识库集合。</returns>
    [HttpGet]
    [ProducesResponseType<IReadOnlyList<KnowledgeBaseResponse>>(StatusCodes.Status200OK)]
    public async Task<ActionResult<IReadOnlyList<KnowledgeBaseResponse>>> ListAsync(CancellationToken cancellationToken)
    {
        IReadOnlyList<global::PeonyAI.KnowledgeBase> knowledgeBases = await knowledgeBaseService
            .ListKnowledgeBasesAsync(cancellationToken)
            .ConfigureAwait(false);
        IReadOnlyList<KnowledgeBaseResponse> response = [.. knowledgeBases.Select(KnowledgeBaseResponse.FromModel)];
        return this.Ok(response);
    }

    /// <summary>获取指定知识库。</summary>
    /// <param name="knowledgeBaseId">知识库标识。</param>
    /// <param name="cancellationToken">取消令牌。</param>
    /// <returns>知识库。</returns>
    [HttpGet("{knowledgeBaseId:guid}")]
    [ProducesResponseType<KnowledgeBaseResponse>(StatusCodes.Status200OK)]
    public async Task<ActionResult<KnowledgeBaseResponse>> GetAsync(
        Guid knowledgeBaseId,
        CancellationToken cancellationToken)
    {
        global::PeonyAI.KnowledgeBase knowledgeBase = await knowledgeBaseService
            .GetKnowledgeBaseAsync(knowledgeBaseId, cancellationToken)
            .ConfigureAwait(false);
        return this.Ok(KnowledgeBaseResponse.FromModel(knowledgeBase));
    }

    /// <summary>创建知识库。</summary>
    /// <param name="request">创建请求。</param>
    /// <param name="cancellationToken">取消令牌。</param>
    /// <returns>创建的知识库。</returns>
    [HttpPost]
    [ProducesResponseType<KnowledgeBaseResponse>(StatusCodes.Status201Created)]
    public async Task<ActionResult<KnowledgeBaseResponse>> CreateAsync(
        KnowledgeBaseCreateRequest request,
        CancellationToken cancellationToken)
    {
        global::PeonyAI.KnowledgeBase knowledgeBase = await knowledgeBaseService
            .CreateKnowledgeBaseAsync(request, this.GetRequiredUserId(), cancellationToken)
            .ConfigureAwait(false);
        KnowledgeBaseResponse response = KnowledgeBaseResponse.FromModel(knowledgeBase);
        return this.Created($"/api/knowledge-bases/{knowledgeBase.Id}", response);
    }

    /// <summary>更新指定知识库。</summary>
    /// <param name="knowledgeBaseId">知识库标识。</param>
    /// <param name="request">更新请求。</param>
    /// <param name="cancellationToken">取消令牌。</param>
    /// <returns>更新后的知识库。</returns>
    [HttpPut("{knowledgeBaseId:guid}")]
    [ProducesResponseType<KnowledgeBaseResponse>(StatusCodes.Status200OK)]
    public async Task<ActionResult<KnowledgeBaseResponse>> UpdateAsync(
        Guid knowledgeBaseId,
        KnowledgeBaseUpdateRequest request,
        CancellationToken cancellationToken)
    {
        global::PeonyAI.KnowledgeBase knowledgeBase = await knowledgeBaseService
            .UpdateKnowledgeBaseAsync(
                knowledgeBaseId,
                request,
                this.GetRequiredUserId(),
                this.GetRequiredIsAdmin(),
                cancellationToken)
            .ConfigureAwait(false);
        return this.Ok(KnowledgeBaseResponse.FromModel(knowledgeBase));
    }

    /// <summary>删除指定知识库。</summary>
    /// <param name="knowledgeBaseId">知识库标识。</param>
    /// <param name="cancellationToken">取消令牌。</param>
    /// <returns>无内容响应。</returns>
    [HttpDelete("{knowledgeBaseId:guid}")]
    [ProducesResponseType(StatusCodes.Status204NoContent)]
    public async Task<IActionResult> DeleteAsync(Guid knowledgeBaseId, CancellationToken cancellationToken)
    {
        _ = await knowledgeBaseService
            .DeleteKnowledgeBaseAsync(
                knowledgeBaseId,
                this.GetRequiredUserId(),
                this.GetRequiredIsAdmin(),
                cancellationToken)
            .ConfigureAwait(false);
        return this.NoContent();
    }
}