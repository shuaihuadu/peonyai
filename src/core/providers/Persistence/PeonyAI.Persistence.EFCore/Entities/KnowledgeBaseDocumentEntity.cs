// Copyright (c) ShuaiHua Du. All rights reserved.

namespace PeonyAI.Persistence.EFCore.Entities;

internal sealed class KnowledgeBaseDocumentEntity : IHasOwner, IHasTimestamps
{
    public Guid Id { get; init; }

    public Guid KnowledgeBaseId { get; init; }

    public Guid OwnerUserId { get; init; }

    public string FileName { get; init; } = string.Empty;

    public string ContentType { get; init; } = string.Empty;

    public long SizeBytes { get; init; }

    public string StorageContainer { get; init; } = string.Empty;

    public string StorageKey { get; init; } = string.Empty;

    public string? ExtractedTextStorageKey { get; init; }

    public KnowledgeBaseDocumentParseStatus ParseStatus { get; init; }

    public string? FailureReason { get; init; }

    public DateTimeOffset CreatedTime { get; init; }

    public DateTimeOffset UpdatedTime { get; init; }
}
