// Copyright (c) ShuaiHua Du. All rights reserved.

namespace PeonyAI.Persistence.EFCore.Entities;

internal sealed class KnowledgeBaseEntity : IHasOwner, IHasTimestamps
{
    public Guid Id { get; init; }

    public Guid OwnerUserId { get; init; }

    public string Name { get; init; } = string.Empty;

    public string Description { get; init; } = string.Empty;

    public DateTimeOffset CreatedTime { get; init; }

    public DateTimeOffset UpdatedTime { get; init; }
}
