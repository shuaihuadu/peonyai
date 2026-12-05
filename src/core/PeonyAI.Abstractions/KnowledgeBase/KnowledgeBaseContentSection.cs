// Copyright (c) ShuaiHua Du. All rights reserved.

namespace PeonyAI;

/// <summary>
/// 表示从知识库文档中解码出的一个有序文本分区。
/// </summary>
public sealed record class KnowledgeBaseContentSection
{
    /// <summary>
    /// 获取分区在原文中的一基序号。
    /// </summary>
    public required int Number { get; init; }

    /// <summary>
    /// 获取分区文本。
    /// </summary>
    public required string Content { get; init; }

    /// <summary>
    /// 获取分区首尾句子是否均在当前分区内完整结束。
    /// </summary>
    public required bool SentencesAreComplete { get; init; }
}
