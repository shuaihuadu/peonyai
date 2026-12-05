// Copyright (c) ShuaiHua Du. All rights reserved.

namespace PeonyAI;

/// <summary>
/// <see cref="KnowledgeBase"/> 具名 Repository。
/// </summary>
public interface IKnowledgeBaseRepository
{
    /// <summary>新增知识库。</summary>
    /// <param name="knowledgeBase">待新增的知识库。</param>
    /// <param name="ct">取消令牌。</param>
    /// <returns>已新增的知识库。</returns>
    Task<KnowledgeBase> AddKnowledgeBase(KnowledgeBase knowledgeBase, CancellationToken ct = default);

    /// <summary>更新知识库。</summary>
    /// <param name="knowledgeBase">待更新的知识库。</param>
    /// <param name="ct">取消令牌。</param>
    /// <returns>更新后的知识库。</returns>
    Task<KnowledgeBase> UpdateKnowledgeBase(KnowledgeBase knowledgeBase, CancellationToken ct = default);

    /// <summary>获取指定知识库。</summary>
    /// <param name="knowledgeBaseId">知识库标识。</param>
    /// <param name="ct">取消令牌。</param>
    /// <returns>知识库。</returns>
    Task<KnowledgeBase> GetKnowledgeBase(Guid knowledgeBaseId, CancellationToken ct = default);

    /// <summary>删除指定知识库。</summary>
    /// <param name="knowledgeBaseId">知识库标识。</param>
    /// <param name="ct">取消令牌。</param>
    /// <returns>删除成功时为 <see langword="true"/>。</returns>
    Task<bool> DeleteKnowledgeBase(Guid knowledgeBaseId, CancellationToken ct = default);

    /// <summary>分页获取知识库。</summary>
    /// <param name="pagination">分页参数。</param>
    /// <param name="sort">排序条件。</param>
    /// <param name="ct">取消令牌。</param>
    /// <returns>知识库分页结果。</returns>
    Task<PagedResult<KnowledgeBase>> ListKnowledgeBases(
        Pagination pagination,
        SortOrder sort,
        CancellationToken ct = default);
}
