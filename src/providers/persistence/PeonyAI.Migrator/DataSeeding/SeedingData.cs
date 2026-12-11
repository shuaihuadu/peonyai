// Copyright (c) ShuaiHua Du. All rights reserved.

namespace PeonyAI.Migrator;

/// <summary>定义工作空间默认数据，每次创建独立实体。</summary>
internal static class SeedingData
{
    internal static UserProfileEntity CreateDefaultProfile() => new()
    {
        Id = "default-profile",
        Name = string.IsNullOrWhiteSpace(Environment.UserName) ? "User" : Environment.UserName,
        Role = "个人用户",
        Tone = "concise",
        Bio = string.Empty,
        IsActive = true,
        UpdatedAt = DateTimeOffset.UtcNow,
    };

    internal static SkillPathEntity CreateDefaultSkillPath() => new()
    {
        Id = "default-skills",
        Path = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.UserProfile), ".peonyai", "skills"),
        Enabled = true,
        BuiltIn = true,
        CreatedAt = DateTimeOffset.UtcNow,
    };

    internal static UserDefinedAgent CreateDefaultPeony()
    {
        using Stream stream = typeof(SeedingData).Assembly.GetManifestResourceStream("PeonyAI.Migrator.DataSeeding.Agents.default.yaml")
            ?? throw new InvalidOperationException("The default Peony configuration resource is missing.");
        using StreamReader reader = new(stream);
        UserDefinedAgent definition = new YamlDotNet.Serialization.DeserializerBuilder()
            .WithTypeMapping<IReadOnlyList<string>, List<string>>()
            .WithNamingConvention(YamlDotNet.Serialization.NamingConventions.CamelCaseNamingConvention.Instance)
            .WithDuplicateKeyChecking()
            .Build()
            .Deserialize<UserDefinedAgent>(reader);
        return definition with { UpdatedAt = DateTimeOffset.UtcNow };
    }
}
