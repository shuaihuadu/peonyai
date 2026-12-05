// Copyright (c) ShuaiHua Du. All rights reserved.

namespace PeonyAI;

/// <summary>
/// 表示可被多个 Agent 引用的独立知识库。
/// </summary>
public sealed record class KnowledgeBase : IHasOwner, IHasTimestamps
{
    /// <summary>
    /// 获取知识库标识。
    /// </summary>
    public required Guid Id { get; init; }

    /// <inheritdoc />
    public required Guid OwnerUserId { get; init; }

    /// <summary>
    /// 获取知识库名称。
    /// </summary>
    public required string Name { get; init; }

    /// <summary>
    /// 获取知识库描述。
    /// </summary>
    public required string Description { get; init; }

    /// <inheritdoc />
    public required DateTimeOffset CreatedTime { get; init; }

    /// <inheritdoc />
    public required DateTimeOffset UpdatedTime { get; init; }
}
