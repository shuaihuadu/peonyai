// Copyright (c) ShuaiHua Du. All rights reserved.

namespace PeonyAI.Persistence.EntityFrameworkCore;

/// <summary>表示用户自定义智能体的持久化配置。</summary>
[Comment("用户自定义智能体")]
internal sealed class UserDefinedAgentEntity
{
    /// <summary>获取或设置智能体的唯一标识。</summary>
    [Key, Required, Comment("智能体标识")]
    public required string Id { get; set; }

    /// <summary>获取或设置智能体的展示名称。</summary>
    [Required, Comment("展示名称")]
    public required string Name { get; set; }

    /// <summary>获取或设置智能体的简介。</summary>
    [Required, Comment("简介")]
    public required string Description { get; set; }

    /// <summary>获取或设置界面展示智能体时使用的标识配色。</summary>
    [Required, Comment("标识配色")]
    public required string AccentColor { get; set; }

    /// <summary>获取或设置指定的模型提供方标识；未指定时为 <see langword="null"/>。</summary>
    [Comment("模型提供方标识")]
    public string? ModelProviderId { get; set; }

    /// <summary>获取或设置指定的模型名称；未指定时为 <see langword="null"/>。</summary>
    [Comment("模型名称")]
    public string? ModelId { get; set; }

    /// <summary>获取或设置交给智能体执行的工作说明。</summary>
    [Required, Comment("工作说明")]
    public required string Instructions { get; set; }

    /// <summary>获取或设置启用的技能标识数组；持久化时转换为 JSON 数组。</summary>
    [Required, Comment("启用的技能标识")]
    public required string[] SkillIds { get; set; }

    /// <summary>获取或设置配置最近一次更新的时间。</summary>
    [Comment("更新时间")]
    public DateTimeOffset UpdatedAt { get; set; }
}
