// Copyright (c) ShuaiHua Du. All rights reserved.

namespace PeonyAI;

/// <summary>
/// 提供独立知识库的浏览和维护操作。
/// </summary>
public interface IKnowledgeBaseService
{
    /// <summary>
    /// 获取当前用户可引用的全部知识库。
    /// </summary>
    /// <param name="ct">取消令牌。</param>
    /// <returns>按更新时间倒序排列的知识库集合。</returns>
    Task<IReadOnlyList<KnowledgeBase>> ListKnowledgeBasesAsync(CancellationToken ct = default);

    /// <summary>
    /// 获取指定知识库。
    /// </summary>
    /// <param name="knowledgeBaseId">知识库标识。</param>
    /// <param name="ct">取消令牌。</param>
    /// <returns>知识库。</returns>
    Task<KnowledgeBase> GetKnowledgeBaseAsync(Guid knowledgeBaseId, CancellationToken ct = default);

    /// <summary>
    /// 创建知识库。
    /// </summary>
    /// <param name="request">创建数据。</param>
    /// <param name="ownerUserId">所有者用户标识。</param>
    /// <param name="ct">取消令牌。</param>
    /// <returns>创建的知识库。</returns>
    Task<KnowledgeBase> CreateKnowledgeBaseAsync(
        KnowledgeBaseCreateRequest request,
        Guid ownerUserId,
        CancellationToken ct = default);

    /// <summary>
    /// 更新知识库。
    /// </summary>
    /// <param name="knowledgeBaseId">知识库标识。</param>
    /// <param name="request">更新数据。</param>
    /// <param name="actorUserId">操作用户标识。</param>
    /// <param name="actorIsAdmin">操作用户是否为管理员。</param>
    /// <param name="ct">取消令牌。</param>
    /// <returns>更新后的知识库。</returns>
    Task<KnowledgeBase> UpdateKnowledgeBaseAsync(
        Guid knowledgeBaseId,
        KnowledgeBaseUpdateRequest request,
        Guid actorUserId,
        bool actorIsAdmin,
        CancellationToken ct = default);

    /// <summary>
    /// 删除知识库。
    /// </summary>
    /// <param name="knowledgeBaseId">知识库标识。</param>
    /// <param name="actorUserId">操作用户标识。</param>
    /// <param name="actorIsAdmin">操作用户是否为管理员。</param>
    /// <param name="ct">取消令牌。</param>
    /// <returns>知识库存在并被删除时为 <see langword="true"/>。</returns>
    Task<bool> DeleteKnowledgeBaseAsync(
        Guid knowledgeBaseId,
        Guid actorUserId,
        bool actorIsAdmin,
        CancellationToken ct = default);
}