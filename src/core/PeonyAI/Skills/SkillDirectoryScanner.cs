// Copyright (c) ShuaiHua Du. All rights reserved.

namespace PeonyAI;

/// <summary>
/// 扫描多个本地技能目录中的 `SKILL.md` 文件并管理各技能的启用状态。
/// </summary>
/// <param name="pathRepository">技能目录仓储。</param>
/// <param name="settings">应用设置存储。</param>
public sealed class SkillDirectoryScanner(ISkillPathRepository pathRepository, IAppSettingsStore settings)
{
    private const string DisabledSkillsSettingKey = "disabled_skills";

    /// <summary>
    /// 扫描全部已启用的本地技能目录并返回发现的技能列表。
    /// </summary>
    /// <param name="cancellationToken">取消令牌。</param>
    /// <returns>按名称排序的技能描述列表。</returns>
    public async Task<IReadOnlyList<SkillDescriptor>> ScanAsync(CancellationToken cancellationToken = default)
    {
        IReadOnlyList<SkillPathRecord> paths = await pathRepository.ListSkillPathsAsync(cancellationToken).ConfigureAwait(false);
        HashSet<string> disabledIds = await this.LoadDisabledSkillIdsAsync(cancellationToken).ConfigureAwait(false);

        Dictionary<string, SkillDescriptor> discovered = new(StringComparer.OrdinalIgnoreCase);
        foreach (SkillPathRecord pathRecord in paths.Where(static p => p.Enabled))
        {
            string expandedRoot = ExpandUserPath(pathRecord.Path);
            if (!Directory.Exists(expandedRoot))
            {
                continue;
            }

            foreach (string skillFile in EnumerateSkillFiles(expandedRoot))
            {
                SkillDescriptor? descriptor = await ParseSkillFileAsync(skillFile, disabledIds, cancellationToken).ConfigureAwait(false);
                if (descriptor is not null && !discovered.ContainsKey(descriptor.Id))
                {
                    discovered[descriptor.Id] = descriptor;
                }
            }
        }

        return discovered.Values
            .OrderBy(static s => s.Name, StringComparer.OrdinalIgnoreCase)
            .ToList();
    }

    /// <summary>
    /// 切换指定技能的启用状态并持久化到本地配置。
    /// </summary>
    /// <param name="skillId">技能唯一标识。</param>
    /// <param name="enabled">目标启用状态。</param>
    /// <param name="cancellationToken">取消令牌。</param>
    /// <returns>异步任务。</returns>
    public async Task SetSkillEnabledAsync(string skillId, bool enabled, CancellationToken cancellationToken = default)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(skillId);
        HashSet<string> disabledIds = await this.LoadDisabledSkillIdsAsync(cancellationToken).ConfigureAwait(false);
        if (enabled)
        {
            disabledIds.Remove(skillId);
        }
        else
        {
            disabledIds.Add(skillId);
        }

        string json = JsonSerializer.Serialize(disabledIds.OrderBy(static id => id, StringComparer.OrdinalIgnoreCase).ToList());
        await settings.SetSettingAsync(DisabledSkillsSettingKey, json, cancellationToken).ConfigureAwait(false);
    }

    /// <summary>
    /// 将以 `~` 开头的路径展开为当前用户主目录的绝对路径。
    /// </summary>
    /// <param name="rawPath">原始路径。</param>
    /// <returns>展开后的完整路径。</returns>
    public static string ExpandUserPath(string rawPath)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(rawPath);
        string trimmed = rawPath.Trim();
        if (trimmed == "~" || trimmed.StartsWith("~/", StringComparison.Ordinal) || trimmed.StartsWith("~\\", StringComparison.Ordinal))
        {
            string home = Environment.GetFolderPath(Environment.SpecialFolder.UserProfile);
            string suffix = trimmed.Length > 2 ? trimmed[2..] : string.Empty;
            return Path.GetFullPath(Path.Combine(home, suffix));
        }

        return Path.GetFullPath(trimmed);
    }

    private async Task<HashSet<string>> LoadDisabledSkillIdsAsync(CancellationToken cancellationToken)
    {
        string? raw = await settings.GetSettingAsync(DisabledSkillsSettingKey, cancellationToken).ConfigureAwait(false);
        if (string.IsNullOrWhiteSpace(raw))
        {
            return new HashSet<string>(StringComparer.OrdinalIgnoreCase);
        }

        List<string> list = JsonSerializer.Deserialize<List<string>>(raw) ?? [];
        return new HashSet<string>(list, StringComparer.OrdinalIgnoreCase);
    }

    private static IEnumerable<string> EnumerateSkillFiles(string rootDirectory)
    {
        string directSkill = Path.Combine(rootDirectory, "SKILL.md");
        if (File.Exists(directSkill))
        {
            yield return directSkill;
        }

        IEnumerable<string> subDirectories;
        try
        {
            subDirectories = Directory.EnumerateDirectories(rootDirectory);
        }
        catch (Exception)
        {
            yield break;
        }

        foreach (string subDir in subDirectories)
        {
            string nestedSkill = Path.Combine(subDir, "SKILL.md");
            if (File.Exists(nestedSkill))
            {
                yield return nestedSkill;
            }
        }
    }

    private static async Task<SkillDescriptor?> ParseSkillFileAsync(
        string filePath,
        HashSet<string> disabledIds,
        CancellationToken cancellationToken)
    {
        try
        {
            string content = await File.ReadAllTextAsync(filePath, cancellationToken).ConfigureAwait(false);
            string folderName = Path.GetFileName(Path.GetDirectoryName(filePath) ?? filePath);
            (string? name, string? description) = ExtractFrontmatter(content);

            string resolvedName = string.IsNullOrWhiteSpace(name) ? folderName : name.Trim();
            string resolvedDesc = string.IsNullOrWhiteSpace(description)
                ? $"Loaded from {filePath}"
                : description.Trim();
            string id = folderName.ToLowerInvariant();
            bool enabled = !disabledIds.Contains(id);
            return new SkillDescriptor(id, resolvedName, resolvedDesc, filePath, enabled);
        }
        catch (Exception)
        {
            return null;
        }
    }

    private static (string? Name, string? Description) ExtractFrontmatter(string content)
    {
        string[] lines = content.Replace("\r\n", "\n", StringComparison.Ordinal).Split('\n');
        if (lines.Length < 3 || !string.Equals(lines[0].Trim(), "---", StringComparison.Ordinal))
        {
            string? heading = lines.FirstOrDefault(static l => l.TrimStart().StartsWith("# ", StringComparison.Ordinal));
            return (heading?.TrimStart('#', ' '), null);
        }

        string? name = null;
        string? description = null;
        for (int i = 1; i < lines.Length; i++)
        {
            string line = lines[i].Trim();
            if (string.Equals(line, "---", StringComparison.Ordinal))
            {
                break;
            }

            if (line.StartsWith("name:", StringComparison.OrdinalIgnoreCase))
            {
                name = TrimYamlScalar(line[5..]);
            }
            else if (line.StartsWith("description:", StringComparison.OrdinalIgnoreCase))
            {
                description = TrimYamlScalar(line[12..]);
            }
        }

        return (name, description);
    }

    private static string TrimYamlScalar(string value)
    {
        return value.Trim().Trim('"', '\'');
    }
}
