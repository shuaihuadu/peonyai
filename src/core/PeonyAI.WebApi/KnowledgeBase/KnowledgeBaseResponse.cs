// Copyright (c) ShuaiHua Du. All rights reserved.

namespace PeonyAI.WebApi.KnowledgeBase;

/// <summary>
/// 表示知识库 API 输出。
/// </summary>
public sealed record class KnowledgeBaseResponse
{
    /// <summary>获取知识库标识。</summary>
    public required Guid Id { get; init; }

    /// <summary>获取所有者用户标识。</summary>
    public required Guid OwnerUserId { get; init; }

    /// <summary>获取知识库名称。</summary>
    public required string Name { get; init; }

    /// <summary>获取知识库描述。</summary>
    public required string Description { get; init; }

    /// <summary>获取创建时间。</summary>
    public required DateTimeOffset CreatedTime { get; init; }

    /// <summary>获取更新时间。</summary>
    public required DateTimeOffset UpdatedTime { get; init; }

    internal static KnowledgeBaseResponse FromModel(global::PeonyAI.KnowledgeBase knowledgeBase) => new()
    {
        Id = knowledgeBase.Id,
        OwnerUserId = knowledgeBase.OwnerUserId,
        Name = knowledgeBase.Name,
        Description = knowledgeBase.Description,
        CreatedTime = knowledgeBase.CreatedTime,
        UpdatedTime = knowledgeBase.UpdatedTime,
    };
}
