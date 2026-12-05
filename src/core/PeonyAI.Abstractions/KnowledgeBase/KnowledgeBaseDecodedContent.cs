// Copyright (c) ShuaiHua Du. All rights reserved.

namespace PeonyAI;

/// <summary>
/// 表示知识库文档的结构化解码结果。
/// </summary>
public sealed record class KnowledgeBaseDecodedContent
{
    /// <summary>
    /// 获取按原文顺序排列的文本分区。
    /// </summary>
    public required IReadOnlyList<KnowledgeBaseContentSection> Sections { get; init; }
}
