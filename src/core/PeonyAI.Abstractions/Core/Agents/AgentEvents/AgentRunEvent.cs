// Copyright (c) ShuaiHua Du. All rights reserved.

namespace PeonyAI;

/// <summary>
/// 表示智能体执行过程中产生的统一流式事件基类。
/// </summary>
[JsonPolymorphic(TypeDiscriminatorPropertyName = "eventType")]
[JsonDerivedType(typeof(TextDeltaEvent), "text_delta")]
[JsonDerivedType(typeof(StepUpdatedEvent), "step_updated")]
[JsonDerivedType(typeof(RunTodoUpdatedEvent), "run_todo_updated")]
[JsonDerivedType(typeof(ApprovalRequiredEvent), "approval_required")]
[JsonDerivedType(typeof(ArtifactProducedEvent), "artifact_produced")]
[JsonDerivedType(typeof(FileChangedEvent), "file_changed")]
[JsonDerivedType(typeof(SessionBoundEvent), "session_bound")]
[JsonDerivedType(typeof(RunCompletedEvent), "run_completed")]
[JsonDerivedType(typeof(RunFailedEvent), "run_failed")]
public abstract record AgentRunEvent
{
    /// <summary>
    /// 获取事件产生时间（UTC）。
    /// </summary>
    public DateTimeOffset Timestamp { get; init; } = DateTimeOffset.UtcNow;
}
