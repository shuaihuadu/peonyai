// Copyright (c) ShuaiHua Du. All rights reserved.

namespace PeonyAI;

/// <summary>
/// 表示独立知识库中的一份文档。
/// </summary>
public sealed record class KnowledgeBaseDocument : IHasOwner, IHasTimestamps
{
    /// <summary>
    /// 获取文档标识。
    /// </summary>
    public required Guid Id { get; init; }

    /// <summary>
    /// 获取文档所属知识库标识。
    /// </summary>
    public required Guid KnowledgeBaseId { get; init; }

    /// <inheritdoc />
    public required Guid OwnerUserId { get; init; }

    /// <summary>
    /// 获取原始文件名。
    /// </summary>
    public required string FileName { get; init; }

    /// <summary>
    /// 获取文件内容类型。
    /// </summary>
    public required string ContentType { get; init; }

    /// <summary>
    /// 获取文件大小（字节）。
    /// </summary>
    public required long SizeBytes { get; init; }

    /// <summary>
    /// 获取原始文件所在的存储容器。
    /// </summary>
    public required string StorageContainer { get; init; }

    /// <summary>
    /// 获取原始文件的存储键。
    /// </summary>
    public required string StorageKey { get; init; }

    /// <summary>
    /// 获取解析后纯文本的存储键；尚未成功解析时为空。
    /// </summary>
    public string? ExtractedTextStorageKey { get; init; }

    /// <summary>
    /// 获取当前解析状态。
    /// </summary>
    public required KnowledgeBaseDocumentParseStatus ParseStatus { get; init; }

    /// <summary>
    /// 获取解析失败原因；非失败状态时为空。
    /// </summary>
    public string? FailureReason { get; init; }

    /// <inheritdoc />
    public required DateTimeOffset CreatedTime { get; init; }

    /// <inheritdoc />
    public required DateTimeOffset UpdatedTime { get; init; }
}
