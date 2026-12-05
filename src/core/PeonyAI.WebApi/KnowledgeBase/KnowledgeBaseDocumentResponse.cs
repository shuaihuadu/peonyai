// Copyright (c) ShuaiHua Du. All rights reserved.

namespace PeonyAI.WebApi.KnowledgeBase;

/// <summary>
/// 表示知识库文档的 API 输出。
/// </summary>
public sealed record class KnowledgeBaseDocumentResponse
{
    /// <summary>获取文档标识。</summary>
    public required Guid Id { get; init; }

    /// <summary>获取文档所属 Agent 标识。</summary>
    public required Guid KnowledgeBaseId { get; init; }

    /// <summary>获取原始文件名。</summary>
    public required string FileName { get; init; }

    /// <summary>获取文件内容类型。</summary>
    public required string ContentType { get; init; }

    /// <summary>获取文件大小（字节）。</summary>
    public required long SizeBytes { get; init; }

    /// <summary>获取解析状态。</summary>
    public required KnowledgeBaseDocumentParseStatus ParseStatus { get; init; }

    /// <summary>获取解析失败原因。</summary>
    public string? FailureReason { get; init; }

    /// <summary>获取创建时间。</summary>
    public required DateTimeOffset CreatedTime { get; init; }

    /// <summary>获取最后更新时间。</summary>
    public required DateTimeOffset UpdatedTime { get; init; }

    internal static KnowledgeBaseDocumentResponse FromModel(KnowledgeBaseDocument document) => new()
    {
        Id = document.Id,
        KnowledgeBaseId = document.KnowledgeBaseId,
        FileName = document.FileName,
        ContentType = document.ContentType,
        SizeBytes = document.SizeBytes,
        ParseStatus = document.ParseStatus,
        FailureReason = document.FailureReason,
        CreatedTime = document.CreatedTime,
        UpdatedTime = document.UpdatedTime,
    };
}
