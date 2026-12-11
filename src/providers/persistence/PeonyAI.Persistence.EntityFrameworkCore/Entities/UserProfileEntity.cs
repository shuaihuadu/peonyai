// Copyright (c) ShuaiHua Du. All rights reserved.

namespace PeonyAI.Persistence.EntityFrameworkCore;

/// <summary>表示本机可切换的用户资料，不代表远程登录账号。</summary>
[Comment("本机用户资料")]
internal sealed class UserProfileEntity
{
    /// <summary>获取或设置资料的唯一标识。</summary>
    [Key, Required, Comment("资料标识")]
    public required string Id { get; set; }

    /// <summary>获取或设置用户称呼。</summary>
    [Required, Comment("用户称呼")]
    public required string Name { get; set; }

    /// <summary>获取或设置供智能体理解用户背景的身份描述，不用于权限控制。</summary>
    [Required, Comment("用户身份")]
    public required string Role { get; set; }

    /// <summary>获取或设置用户偏好的沟通风格。</summary>
    [Required, Comment("沟通风格")]
    public required string Tone { get; set; }

    /// <summary>获取或设置用户的背景说明。</summary>
    [Required, Comment("背景说明")]
    public required string Bio { get; set; }

    /// <summary>获取或设置该资料是否为当前使用的身份。</summary>
    [Comment("是否为当前身份")]
    public bool IsActive { get; set; }

    /// <summary>获取或设置资料最近一次更新的时间。</summary>
    [Comment("更新时间")]
    public DateTimeOffset UpdatedAt { get; set; }
}
