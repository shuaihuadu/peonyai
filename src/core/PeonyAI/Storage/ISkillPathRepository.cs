// Copyright (c) ShuaiHua Du. All rights reserved.

namespace PeonyAI.Storage;

/// <summary>本机技能目录仓储契约。</summary>
public interface ISkillPathRepository
{
    /// <inheritdoc cref="PeonySqliteStore.ListSkillPathsAsync" />
    Task<IReadOnlyList<SkillPathRecord>> ListSkillPathsAsync(CancellationToken cancellationToken = default);

    /// <inheritdoc cref="PeonySqliteStore.AddSkillPathAsync" />
    Task<SkillPathRecord> AddSkillPathAsync(string path, CancellationToken cancellationToken = default);

    /// <inheritdoc cref="PeonySqliteStore.SetSkillPathEnabledAsync" />
    Task<bool> SetSkillPathEnabledAsync(string id, bool enabled, CancellationToken cancellationToken = default);

    /// <inheritdoc cref="PeonySqliteStore.DeleteSkillPathAsync" />
    Task<bool> DeleteSkillPathAsync(string id, CancellationToken cancellationToken = default);
}
