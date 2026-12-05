// Copyright (c) ShuaiHua Du. All rights reserved.

namespace PeonyAI;

/// <summary>
/// 定义将知识库文档内容解码为结构化文本分区的端口。
/// </summary>
public interface IKnowledgeBaseContentDecoder
{
    /// <summary>
    /// 获取解码器所属 Provider 的稳定名称。
    /// </summary>
    string ProviderName { get; }

    /// <summary>
    /// 判断当前解码器是否支持指定内容类型。
    /// </summary>
    /// <param name="contentType">文档 MIME 内容类型。</param>
    /// <returns>支持该内容类型时返回 <see langword="true"/>；否则返回 <see langword="false"/>。</returns>
    bool SupportsContentType(string contentType);

    /// <summary>
    /// 将文档内容解码为有序文本分区。
    /// </summary>
    /// <param name="content">待解码的文档内容流。</param>
    /// <param name="contentType">文档 MIME 内容类型。</param>
    /// <param name="ct">取消令牌。</param>
    /// <returns>结构化的文档解码结果。</returns>
    Task<KnowledgeBaseDecodedContent> DecodeAsync(
        Stream content,
        string contentType,
        CancellationToken ct = default);
}
