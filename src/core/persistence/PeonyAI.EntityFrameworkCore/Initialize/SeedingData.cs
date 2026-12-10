// Copyright (c) ShuaiHua Du. All rights reserved.

namespace PeonyAI.EntityFrameworkCore;

/// <summary>集中定义默认种子标识与内容，每次创建独立实体以避免共享跟踪状态。</summary>
internal static class SeedingData
{
    /// <summary>默认资料标识。</summary>
    internal const string DefaultProfileId = "default-profile";

    /// <summary>无法取得系统用户名时的默认名称。</summary>
    internal const string DefaultProfileName = "User";

    /// <summary>默认资料角色。</summary>
    internal const string DefaultProfileRole = "个人用户";

    /// <summary>默认交流风格。</summary>
    internal const string DefaultProfileTone = "concise";

    /// <summary>默认内置技能目录标识。</summary>
    internal const string DefaultSkillPathId = "default-skills";

    /// <summary>用户目录下的应用数据目录名称。</summary>
    internal const string ApplicationDirectoryName = ".peonyai";

    /// <summary>应用数据目录下的技能目录名称。</summary>
    internal const string SkillsDirectoryName = "skills";

    /// <summary>按当前系统用户名和时间创建默认资料。</summary>
    /// <returns>未被上下文跟踪的默认资料实体。</returns>
    internal static UserProfileEntity CreateDefaultProfile() => new()
    {
        Id = DefaultProfileId,
        Name = string.IsNullOrWhiteSpace(Environment.UserName) ? DefaultProfileName : Environment.UserName,
        Role = DefaultProfileRole,
        Tone = DefaultProfileTone,
        Bio = string.Empty,
        IsActive = true,
        UpdatedAt = DateTimeOffset.UtcNow,
    };

    /// <summary>按当前用户目录和时间创建默认内置技能目录。</summary>
    /// <returns>未被上下文跟踪的默认技能目录实体。</returns>
    internal static SkillPathEntity CreateDefaultSkillPath() => new()
    {
        Id = DefaultSkillPathId,
        Path = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.UserProfile), ApplicationDirectoryName, SkillsDirectoryName),
        Enabled = true,
        BuiltIn = true,
        CreatedAt = DateTimeOffset.UtcNow,
    };
}
