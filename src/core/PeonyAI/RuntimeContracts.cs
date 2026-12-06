// Copyright (c) ShuaiHua Du. All rights reserved.

namespace PeonyAI;

internal sealed record CreateWorkspaceRequest(string Path);
internal sealed record CreateTaskRequest(string Prompt);
internal sealed record WorkspaceResponse(Guid Id, string Name, string Path, DateTimeOffset CreatedAt, DateTimeOffset UpdatedAt);
internal sealed record TaskResponse(Guid Id, Guid WorkspaceId, string Prompt, string Status, string Output, string RuntimeId, DateTimeOffset CreatedAt, DateTimeOffset UpdatedAt);
internal sealed record RuntimeDescriptor(string Id, string Name, string Kind, bool Available, string? Command, IReadOnlyList<string> Arguments);
