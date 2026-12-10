// Copyright (c) ShuaiHua Du. All rights reserved.

namespace PeonyAI;

/// <summary>本机技能目录仓储契约。</summary>
public interface ISkillPathRepository
{
    /// <summary>列出所有配置的技能目录路径。</summary>
    /// <param name="cancellationToken">取消令牌。</param>
    /// <returns>技能目录路径列表。</returns>
    Task<IReadOnlyList<SkillPathRecord>> ListSkillPathsAsync(CancellationToken cancellationToken = default);

    /// <summary>新增本机技能目录路径。</summary>
    /// <param name="path">目录路径。</param>
    /// <param name="enabled">是否启用。</param>
    /// <param name="cancellationToken">取消令牌。</param>
    /// <returns>保存后的目录记录。</returns>
    Task<SkillPathRecord> AddSkillPathAsync(string path, bool enabled, CancellationToken cancellationToken = default);

    /// <summary>切换指定技能目录的启用状态。</summary>
    /// <param name="id">目录记录标识。</param>
    /// <param name="enabled">是否启用。</param>
    /// <param name="cancellationToken">取消令牌。</param>
    /// <returns>是否更新了记录。</returns>
    Task<bool> SetSkillPathEnabledAsync(string id, bool enabled, CancellationToken cancellationToken = default);

    /// <summary>删除指定技能目录路径。</summary>
    /// <param name="id">目录记录标识。</param>
    /// <param name="cancellationToken">取消令牌。</param>
    /// <returns>是否删除了记录。</returns>
    Task<bool> DeleteSkillPathAsync(string id, CancellationToken cancellationToken = default);
}
