// Copyright (c) ShuaiHua Du. All rights reserved.

namespace PeonyAI.Abstractions.Extensions;

/// <summary>
/// 描述从本机目录发现的技能元数据。
/// </summary>
/// <param name="Id">获取技能唯一标识。</param>
/// <param name="Name">获取技能名称。</param>
/// <param name="Description">获取技能简介。</param>
/// <param name="SourcePath">获取对应的 SKILL.md 绝对路径。</param>
/// <param name="Enabled">获取是否启用。</param>
public sealed record SkillDescriptor(
    string Id,
    string Name,
    string Description,
    string SourcePath,
    bool Enabled);
