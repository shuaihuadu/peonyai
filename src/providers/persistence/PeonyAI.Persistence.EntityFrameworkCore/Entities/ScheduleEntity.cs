// Copyright (c) ShuaiHua Du. All rights reserved.

namespace PeonyAI.Persistence.EntityFrameworkCore;

/// <summary>表示定时任务计划及最近一次执行的摘要。</summary>
[Comment("定时任务计划")]
internal sealed class ScheduleEntity
{
    /// <summary>获取或设置计划的唯一标识。</summary>
    [Key, Required, Comment("计划标识")]
    public required string Id { get; set; }

    /// <summary>获取或设置计划的展示名称。</summary>
    [Required, Comment("任务名称")]
    public required string Name { get; set; }

    /// <summary>获取或设置供调度器解析的执行频率表达式。</summary>
    [Required, Comment("执行频率")]
    public required string Cadence { get; set; }

    /// <summary>获取或设置执行计划时使用的智能体标识。</summary>
    [Required, Comment("智能体标识")]
    public required string AgentId { get; set; }

    /// <summary>获取或设置执行计划的目标文件夹标识。</summary>
    [Comment("目标文件夹标识")]
    public Guid FolderId { get; set; }

    /// <summary>获取或设置交给智能体的任务内容。</summary>
    [Required, Comment("执行内容")]
    public required string Prompt { get; set; }

    /// <summary>获取或设置计划是否参与自动调度。</summary>
    [Comment("是否启用")]
    public bool Enabled { get; set; }

    /// <summary>获取或设置最近一次执行的摘要；没有摘要时为 <see langword="null"/>。</summary>
    [Comment("最近执行摘要")]
    public string? LastRunSummary { get; set; }

    /// <summary>获取或设置计划配置或执行摘要最近一次更新的时间。</summary>
    [Comment("更新时间")]
    public DateTimeOffset UpdatedAt { get; set; }

    /// <summary>获取或设置执行频率所使用的 IANA 时区标识；未指定时为 <see langword="null"/>。</summary>
    [Comment("IANA 时区标识")]
    public string? TimeZoneId { get; set; }
}
