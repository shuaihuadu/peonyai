// Copyright (c) ShuaiHua Du. All rights reserved.

namespace PeonyAI.Persistence.EntityFrameworkCore;

/// <summary>表示持久化的任务事件，用于按序号增量读取事件流。</summary>
[Index(nameof(TaskId), nameof(Seq), Name = "ix_task_events_task_seq")]
[Comment("任务流式事件")]
internal sealed class TaskEventEntity
{
    /// <summary>获取或设置数据库生成的全局事件序号，不是单个任务内的连续编号。</summary>
    [Key, DatabaseGenerated(DatabaseGeneratedOption.Identity), Comment("事件序号")]
    public long Seq { get; set; }

    /// <summary>获取或设置事件所属任务的标识。</summary>
    [Comment("任务标识")]
    public Guid TaskId { get; set; }

    /// <summary>获取或设置事件类型。</summary>
    [Required, Comment("事件类型")]
    public required string EventType { get; set; }

    /// <summary>获取或设置序列化后的 JSON 事件载荷。</summary>
    [Required, Comment("事件载荷")]
    public required string Payload { get; set; }

    /// <summary>获取或设置事件的记录时间。</summary>
    [Comment("记录时间")]
    public DateTimeOffset CreatedAt { get; set; }
}
