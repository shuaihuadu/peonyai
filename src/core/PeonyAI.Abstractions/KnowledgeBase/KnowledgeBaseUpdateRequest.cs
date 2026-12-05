// Copyright (c) ShuaiHua Du. All rights reserved.

namespace PeonyAI;

/// <summary>
/// 表示更新知识库所需的数据。
/// </summary>
public sealed record class KnowledgeBaseUpdateRequest
{
    /// <summary>
    /// 获取知识库名称。
    /// </summary>
    public required string Name { get; init; }

    /// <summary>
    /// 获取知识库描述。
    /// </summary>
    public required string Description { get; init; }
}
