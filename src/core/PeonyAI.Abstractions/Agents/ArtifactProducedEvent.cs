// Copyright (c) ShuaiHua Du. All rights reserved.

using PeonyAI.Abstractions.Folders;

namespace PeonyAI.Abstractions.Agents;

/// <summary>
/// 表示任务生成或更新了可预览成果的事件。
/// </summary>
/// <param name="Artifact">获取生成的成果元数据。</param>
public sealed record ArtifactProducedEvent(ArtifactInfo Artifact) : AgentRunEvent;
