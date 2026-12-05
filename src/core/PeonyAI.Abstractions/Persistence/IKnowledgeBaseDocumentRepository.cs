// Copyright (c) ShuaiHua Du. All rights reserved.

namespace PeonyAI;

/// <summary>
/// 提供知识库文档的持久化操作。
/// </summary>
public interface IKnowledgeBaseDocumentRepository
{
    /// <summary>
    /// 新增知识库文档。
    /// </summary>
    /// <param name="document">待新增文档。</param>
    /// <param name="ct">取消令牌。</param>
    /// <returns>已新增文档。</returns>
    Task<KnowledgeBaseDocument> AddDocument(KnowledgeBaseDocument document, CancellationToken ct = default);

    /// <summary>
    /// 按标识获取知识库文档。
    /// </summary>
    /// <param name="documentId">文档标识。</param>
    /// <param name="ct">取消令牌。</param>
    /// <returns>匹配的文档。</returns>
    /// <exception cref="KeyNotFoundException">文档不存在。</exception>
    Task<KnowledgeBaseDocument> GetDocument(Guid documentId, CancellationToken ct = default);

    /// <summary>
    /// 获取指定知识库的全部文档。
    /// </summary>
    /// <param name="knowledgeBaseId">知识库标识。</param>
    /// <param name="ct">取消令牌。</param>
    /// <returns>按创建时间倒序排列的文档集合。</returns>
    Task<IReadOnlyList<KnowledgeBaseDocument>> ListDocumentsByKnowledgeBase(
        Guid knowledgeBaseId,
        CancellationToken ct = default);

    /// <summary>
    /// 更新知识库文档。
    /// </summary>
    /// <param name="document">待更新文档。</param>
    /// <param name="ct">取消令牌。</param>
    /// <returns>文档存在并被更新时为 <see langword="true"/>；否则为 <see langword="false"/>。</returns>
    Task<bool> UpdateDocument(KnowledgeBaseDocument document, CancellationToken ct = default);

    /// <summary>
    /// 删除知识库文档。
    /// </summary>
    /// <param name="documentId">文档标识。</param>
    /// <param name="ct">取消令牌。</param>
    /// <returns>文档存在并被删除时为 <see langword="true"/>；否则为 <see langword="false"/>。</returns>
    Task<bool> DeleteDocument(Guid documentId, CancellationToken ct = default);
}
