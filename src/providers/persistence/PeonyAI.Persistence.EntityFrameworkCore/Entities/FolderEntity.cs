// Copyright (c) ShuaiHua Du. All rights reserved.

namespace PeonyAI.Persistence.EntityFrameworkCore;

/// <summary>表示绑定到工作区的本机文件夹，同一路径只保存一条记录。</summary>
[Index(nameof(Path), IsUnique = true)]
[Comment("绑定的本机文件夹")]
internal sealed class FolderEntity
{
    /// <summary>获取或设置由应用生成的文件夹唯一标识。</summary>
    [Key, DatabaseGenerated(DatabaseGeneratedOption.None), Comment("文件夹标识")]
    public Guid Id { get; set; }

    /// <summary>获取或设置文件夹的展示名称。</summary>
    [Required, Comment("展示名称")]
    public required string Name { get; set; }

    /// <summary>获取或设置规范化后的本机绝对路径。</summary>
    [Required, Comment("绝对路径")]
    public required string Path { get; set; }

    /// <summary>获取或设置首次绑定的时间，后续更新保留原值。</summary>
    [Comment("创建时间")]
    public DateTimeOffset CreatedAt { get; set; }

    /// <summary>获取或设置绑定信息最近一次更新的时间。</summary>
    [Comment("更新时间")]
    public DateTimeOffset UpdatedAt { get; set; }
}
