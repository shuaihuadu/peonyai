// Copyright (c) ShuaiHua Du. All rights reserved.

namespace PeonyAI.Persistence.EntityFrameworkCore;

/// <summary>表示一次定时任务执行的结果记录。</summary>
[Comment("定时任务执行历史")]
internal sealed class ScheduleRunEntity
{
    /// <summary>获取或设置执行记录的唯一标识。</summary>
    [Key, Required, Comment("执行记录标识")]
    public required string Id { get; set; }

    /// <summary>获取或设置本次执行所属计划的标识。</summary>
    [Required, Comment("计划标识")]
    public required string ScheduleId { get; set; }

    /// <summary>获取或设置关联任务的标识。</summary>
    [Comment("关联任务标识")]
    public Guid? TaskId { get; set; }

    /// <summary>获取或设置本次执行的结果状态。</summary>
    [Required, Comment("执行状态")]
    public required string Status { get; set; }

    /// <summary>获取或设置本次执行的结果摘要。</summary>
    [Required, Comment("结果摘要")]
    public required string Summary { get; set; }

    /// <summary>获取或设置本次执行结果的记录时间。</summary>
    [Comment("执行时间")]
    public DateTimeOffset ExecutedAt { get; set; }
}
