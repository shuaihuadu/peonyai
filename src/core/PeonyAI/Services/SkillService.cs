// Copyright (c) ShuaiHua Du. All rights reserved.

namespace PeonyAI;

/// <summary>本机技能扫描与路径管理服务。</summary>
/// <param name="store">本机技能目录仓储。</param>
/// <param name="scanner">技能扫描器。</param>
public sealed class SkillService(ISkillPathRepository store, SkillDirectoryScanner scanner)
{
    /// <inheritdoc cref="SkillDirectoryScanner.ScanAsync" />
    public Task<IReadOnlyList<SkillDescriptor>> ScanAsync(CancellationToken ct) => scanner.ScanAsync(ct);

    /// <inheritdoc cref="SkillDirectoryScanner.SetSkillEnabledAsync" />
    public Task SetEnabledAsync(string id, bool enabled, CancellationToken ct) => scanner.SetSkillEnabledAsync(id, enabled, ct);

    /// <inheritdoc cref="ISkillPathRepository.ListSkillPathsAsync" />
    public Task<IReadOnlyList<SkillPathRecord>> ListPathsAsync(CancellationToken ct) => store.ListSkillPathsAsync(ct);

    /// <inheritdoc cref="ISkillPathRepository.AddSkillPathAsync" />
    public Task<SkillPathRecord> AddPathAsync(string path, CancellationToken ct)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(path);
        return store.AddSkillPathAsync(path.Trim(), true, ct);
    }

    /// <inheritdoc cref="ISkillPathRepository.SetSkillPathEnabledAsync" />
    public Task<bool> SetPathEnabledAsync(string id, bool enabled, CancellationToken ct) => store.SetSkillPathEnabledAsync(id, enabled, ct);

    /// <inheritdoc cref="ISkillPathRepository.DeleteSkillPathAsync" />
    public async Task<bool> DeletePathAsync(string id, CancellationToken ct)
    {
        IReadOnlyList<SkillPathRecord> paths = await store.ListSkillPathsAsync(ct).ConfigureAwait(false);
        if (paths.Any(path => path.Id == id && path.BuiltIn))
        {
            return false;
        }

        return await store.DeleteSkillPathAsync(id, ct).ConfigureAwait(false);
    }
}
