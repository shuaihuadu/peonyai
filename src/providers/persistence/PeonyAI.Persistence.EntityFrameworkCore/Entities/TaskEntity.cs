// Copyright (c) ShuaiHua Du. All rights reserved.

namespace PeonyAI.Persistence.EntityFrameworkCore;

/// <summary>表示任务主记录及其外部运行时会话关联。</summary>
[Comment("任务主记录")]
internal sealed class TaskEntity
{
    /// <summary>获取或设置由应用生成的任务唯一标识。</summary>
    [Key, DatabaseGenerated(DatabaseGeneratedOption.None), Comment("任务标识")]
    public Guid Id { get; set; }

    /// <summary>获取或设置任务所属文件夹的标识。</summary>
    [Comment("文件夹标识")]
    public Guid? FolderId { get; set; }

    /// <summary>获取或设置任务标题。</summary>
    [Required, Comment("任务标题")]
    public required string Title { get; set; }

    /// <summary>获取或设置执行任务的智能体标识。</summary>
    [Required, Comment("智能体标识")]
    public required string AgentId { get; set; }

    /// <summary>获取或设置任务的协作执行模式。</summary>
    [Comment("协作模式")]
    public AgentExecutionMode ExecutionMode { get; set; }

    /// <summary>获取或设置任务当前状态。</summary>
    [Required, Comment("任务状态")]
    public required string Status { get; set; }

    /// <summary>获取或设置外部运行时的会话标识；尚未关联时为 <see langword="null"/>。</summary>
    [Comment("外部运行时会话标识")]
    public string? ExternalSessionId { get; set; }

    /// <summary>获取或设置任务创建时间。</summary>
    [Comment("创建时间")]
    public DateTimeOffset CreatedAt { get; set; }

    /// <summary>获取或设置任务最近一次状态更新时间。</summary>
    [Comment("更新时间")]
    public DateTimeOffset UpdatedAt { get; set; }

    /// <summary>
    /// 获取或设置置顶顺序；未置顶时为空。
    /// </summary>
    [Comment("置顶顺序")]
    public long? PinOrder { get; set; }
}
