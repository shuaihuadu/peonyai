// Copyright (c) ShuaiHua Du. All rights reserved.

namespace PeonyAI.Persistence.EntityFrameworkCore;

/// <summary>表示按键保存的应用设置，不用于存储 API Key 等敏感凭据。</summary>
[Comment("应用设置")]
internal sealed class AppSettingEntity
{
    /// <summary>获取或设置唯一的设置键。</summary>
    [Key, Required, Comment("设置键")]
    public required string Key { get; set; }

    /// <summary>获取或设置序列化后的 JSON 设置值。</summary>
    [Required, Comment("设置内容")]
    public required string Value { get; set; }
}
