// Copyright (c) ShuaiHua Du. All rights reserved.

namespace PeonyAI.Persistence.EntityFrameworkCore;

/// <summary>表示任务中的文件变更及恢复所需的备份信息。</summary>
[Comment("文件变更与恢复记录")]
internal sealed class FileChangeEntity
{
    /// <summary>获取或设置由调用方提供的变更唯一标识。</summary>
    [Key, DatabaseGenerated(DatabaseGeneratedOption.None), Comment("变更标识")]
    public Guid Id { get; set; }

    /// <summary>获取或设置变更所属任务的标识。</summary>
    [Comment("任务标识")]
    public Guid TaskId { get; set; }

    /// <summary>获取或设置相对于任务文件夹的文件路径。</summary>
    [Required, Comment("相对路径")]
    public required string RelativePath { get; set; }

    /// <summary>获取或设置文件变更的类型。</summary>
    [Comment("变更类型")]
    public FileChangeType ChangeType { get; set; }

    /// <summary>获取或设置恢复所需的备份文件路径；没有备份时为 <see langword="null"/>。</summary>
    [Comment("备份文件路径")]
    public string? BackupBlobPath { get; set; }

    /// <summary>获取或设置供界面预览的纯文本差异摘要，不是 JSON 文档；无摘要时为 <see langword="null"/>。</summary>
    [Comment("文本差异摘要")]
    public string? DiffPreview { get; set; }

    /// <summary>获取或设置该文件变更是否已恢复。</summary>
    [Comment("是否已恢复")]
    public bool Restored { get; set; }

    /// <summary>获取或设置变更记录的创建时间。</summary>
    [Comment("创建时间")]
    public DateTimeOffset CreatedAt { get; set; }
}
