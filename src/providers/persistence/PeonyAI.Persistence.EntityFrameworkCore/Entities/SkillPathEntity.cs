// Copyright (c) ShuaiHua Du. All rights reserved.

namespace PeonyAI.Persistence.EntityFrameworkCore;

/// <summary>表示供技能发现使用的本机目录及扫描开关。</summary>
[Index(nameof(Path), IsUnique = true)]
[Comment("技能目录配置")]
internal sealed class SkillPathEntity
{
    /// <summary>获取或设置目录记录的唯一标识。</summary>
    [Key, Required, Comment("目录记录标识")]
    public required string Id { get; set; }

    /// <summary>获取或设置技能目录路径，同一路径只保存一条记录。</summary>
    [Required, Comment("目录路径")]
    public required string Path { get; set; }

    /// <summary>获取或设置该目录是否参与技能扫描。</summary>
    [Comment("是否启用扫描")]
    public bool Enabled { get; set; }

    /// <summary>获取或设置该目录是否为系统默认目录；删除接口保留这类记录。</summary>
    [Comment("是否为默认目录")]
    public bool BuiltIn { get; set; }

    /// <summary>获取或设置目录首次加入工作区的时间。</summary>
    [Comment("创建时间")]
    public DateTimeOffset CreatedAt { get; set; }
}
