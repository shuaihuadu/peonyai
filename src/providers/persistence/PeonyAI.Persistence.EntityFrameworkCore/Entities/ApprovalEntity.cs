// Copyright (c) ShuaiHua Du. All rights reserved.

namespace PeonyAI.Persistence.EntityFrameworkCore;

/// <summary>表示任务审批的持久化记录及处理结果。</summary>
[Comment("任务审批记录")]
internal sealed class ApprovalEntity
{
    /// <summary>获取或设置审批记录的唯一标识。</summary>
    [Key, Required, Comment("审批标识")]
    public required string Id { get; set; }

    /// <summary>获取或设置审批所属任务的标识。</summary>
    [Comment("任务标识")]
    public Guid TaskId { get; set; }

    /// <summary>获取或设置向用户展示的审批标题。</summary>
    [Required, Comment("审批标题")]
    public required string Title { get; set; }

    /// <summary>获取或设置待审批操作的预览内容。</summary>
    [Required, Comment("审批预览")]
    public required string Preview { get; set; }

    /// <summary>获取或设置审批当前状态。</summary>
    [Required, Comment("审批状态")]
    public required string Status { get; set; }

    /// <summary>获取或设置审批记录的创建时间。</summary>
    [Comment("创建时间")]
    public DateTimeOffset CreatedAt { get; set; }

    /// <summary>获取或设置审批处理时间；尚未处理时为 <see langword="null"/>。</summary>
    [Comment("处理时间")]
    public DateTimeOffset? ResolvedAt { get; set; }
}
