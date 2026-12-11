// Copyright (c) ShuaiHua Du. All rights reserved.

namespace PeonyAI;

/// <summary>
/// 表示用户在应用内设计的自定义智能体定义。
/// </summary>
/// <param name="Id">获取用户自定义智能体唯一标识。</param>
/// <param name="Name">获取展示名称。</param>
/// <param name="Description">获取一句话简介。</param>
/// <param name="AccentColor">获取标识配色。</param>
/// <param name="ModelProviderId">获取绑定的模型提供方标识。</param>
/// <param name="ModelId">获取使用的模型名称。</param>
/// <param name="Instructions">获取工作说明与系统指令。</param>
/// <param name="SkillIds">获取启用的技能标识列表。</param>
/// <param name="UpdatedAt">获取最后更新时间。</param>
public sealed record UserDefinedAgent(
    string Id,
    string Name,
    string Description,
    string AccentColor,
    string? ModelProviderId,
    string? ModelId,
    string Instructions,
    IReadOnlyList<string> SkillIds,
    DateTimeOffset UpdatedAt)
{
    /// <summary>创建供默认定义反序列化使用的智能体。</summary>
    public UserDefinedAgent() : this(string.Empty, string.Empty, string.Empty, string.Empty, null, null, string.Empty, [], default)
    {
    }
}
