// Copyright (c) ShuaiHua Du. All rights reserved.

namespace PeonyAI;

internal sealed record ApprovalEntity(string Id, Guid TaskId, string Title, string Preview, string Status, DateTimeOffset CreatedAt, DateTimeOffset? ResolvedAt);
