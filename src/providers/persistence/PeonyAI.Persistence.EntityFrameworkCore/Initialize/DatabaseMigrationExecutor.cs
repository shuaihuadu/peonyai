// Copyright (c) ShuaiHua Du. All rights reserved.

namespace PeonyAI.Persistence.EntityFrameworkCore;

/// <summary>先执行数据库结构迁移，再按注册顺序初始化模块种子数据。</summary>
/// <param name="databaseMigrator">所选持久化 Provider 的迁移器。</param>
/// <param name="seedDataContributors">迁移宿主注册的种子数据贡献者。</param>
public sealed class DatabaseMigrationExecutor(
    IDatabaseMigrator databaseMigrator,
    IEnumerable<IDatabaseSeedDataContributor> seedDataContributors)
{
    /// <summary>执行结构迁移和种子初始化。</summary>
    /// <param name="cancellationToken">取消令牌。</param>
    /// <returns>结构迁移结果。</returns>
    public async Task<DatabaseMigrationResult> MigrateAsync(CancellationToken cancellationToken = default)
    {
        DatabaseMigrationResult result = await databaseMigrator.MigrateAsync(cancellationToken).ConfigureAwait(false);
        foreach (IDatabaseSeedDataContributor contributor in seedDataContributors)
        {
            cancellationToken.ThrowIfCancellationRequested();
            await contributor.SeedAsync(cancellationToken).ConfigureAwait(false);
        }

        cancellationToken.ThrowIfCancellationRequested();
        return result;
    }
}
