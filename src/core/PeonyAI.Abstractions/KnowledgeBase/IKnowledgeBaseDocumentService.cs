// Copyright (c) ShuaiHua Du. All rights reserved.

namespace PeonyAI;

/// <summary>
/// 提供独立知识库文档的上传、查询和删除操作。
/// </summary>
public interface IKnowledgeBaseDocumentService
{
    /// <summary>
    /// 上传文档并投递异步解析任务。
    /// </summary>
    /// <param name="knowledgeBaseId">目标知识库标识。</param>
    /// <param name="actorUserId">当前用户标识。</param>
    /// <param name="actorIsAdmin">当前用户是否为管理员。</param>
    /// <param name="fileName">原始文件名。</param>
    /// <param name="contentType">文件内容类型。</param>
    /// <param name="sizeBytes">文件大小（字节）。</param>
    /// <param name="content">文件内容流。</param>
    /// <param name="ct">取消令牌。</param>
    /// <returns>处于待解析状态的文档。</returns>
    Task<KnowledgeBaseDocument> UploadDocumentAsync(
        Guid knowledgeBaseId,
        Guid actorUserId,
        bool actorIsAdmin,
        string fileName,
        string contentType,
        long sizeBytes,
        Stream content,
        CancellationToken ct = default);

    /// <summary>
    /// 获取指定知识库的文档。
    /// </summary>
    /// <param name="knowledgeBaseId">目标知识库标识。</param>
    /// <param name="ct">取消令牌。</param>
    /// <returns>按创建时间倒序排列的文档集合。</returns>
    Task<IReadOnlyList<KnowledgeBaseDocument>> ListDocumentsAsync(
        Guid knowledgeBaseId,
        CancellationToken ct = default);

    /// <summary>
    /// 删除当前用户拥有的知识库文档及其存储对象。
    /// </summary>
    /// <param name="knowledgeBaseId">目标知识库标识。</param>
    /// <param name="documentId">文档标识。</param>
    /// <param name="actorUserId">当前用户标识。</param>
    /// <param name="actorIsAdmin">当前用户是否为管理员。</param>
    /// <param name="ct">取消令牌。</param>
    /// <returns>文档存在并被删除时为 <see langword="true"/>；否则为 <see langword="false"/>。</returns>
    Task<bool> DeleteDocumentAsync(
        Guid knowledgeBaseId,
        Guid documentId,
        Guid actorUserId,
        bool actorIsAdmin,
        CancellationToken ct = default);
}
