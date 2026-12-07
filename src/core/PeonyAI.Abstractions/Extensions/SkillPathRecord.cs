// Copyright (c) ShuaiHua Du. All rights reserved.

namespace PeonyAI.Abstractions.Extensions;

/// <summary>
/// 表示配置在本地的技能目录路径。
/// </summary>
/// <param name="Id">获取路径记录标识。</param>
/// <param name="Path">获取本机目录路径。</param>
/// <param name="Enabled">获取是否启用该目录扫描。</param>
/// <param name="BuiltIn">获取是否为系统默认目录。</param>
/// <param name="CreatedAt">获取创建时间。</param>
public sealed record SkillPathRecord(
    string Id,
    string Path,
    bool Enabled,
    bool BuiltIn,
    DateTimeOffset CreatedAt);
