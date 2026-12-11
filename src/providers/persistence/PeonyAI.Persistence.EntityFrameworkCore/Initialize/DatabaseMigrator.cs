// Copyright (c) ShuaiHua Du. All rights reserved.

namespace PeonyAI.Persistence.EntityFrameworkCore;

/// <summary>使用所选 Provider 的上下文执行幂等 EF 迁移及官方种子回调，并拒绝自动接管已有业务表。</summary>
/// <param name="dbContextFactory">创建配置好连接和迁移程序集的上下文工厂。</param>
public sealed class DatabaseMigrator(IPeonyAIDbContextFactory dbContextFactory) : IDatabaseMigrator
{
    /// <summary>应用待执行的迁移并触发种子回调，已有数据库必须由当前迁移体系管理。</summary>
    /// <param name="cancellationToken">取消标记。</param>
    /// <returns>本次执行及数据库迁移历史的结果。</returns>
    /// <remarks>没有待执行迁移时仍执行种子回调；返回值只描述数据库结构迁移。</remarks>
    public async Task<DatabaseMigrationResult> MigrateAsync(CancellationToken cancellationToken = default)
    {
        await using PeonyAIDbContext context = dbContextFactory.Build();
        string[] migrations = [.. context.Database.GetMigrations()];
        if (migrations.Length == 0)
        {
            throw new InvalidOperationException("The selected provider does not contain any database migrations.");
        }

        IRelationalDatabaseCreator creator = context.GetService<IRelationalDatabaseCreator>();
        bool existed = await creator.ExistsAsync(cancellationToken).ConfigureAwait(false);
        string[] before = (await context.Database.GetAppliedMigrationsAsync(cancellationToken).ConfigureAwait(false)).ToArray();
        if (existed && before.Length == 0 && await creator.HasTablesAsync(cancellationToken).ConfigureAwait(false))
        {
            throw new InvalidOperationException("The database contains tables without EF migration history. Existing data must be migrated explicitly before using this provider.");
        }

        await context.Database.MigrateAsync(cancellationToken).ConfigureAwait(false);
        string[] after = (await context.Database.GetAppliedMigrationsAsync(cancellationToken).ConfigureAwait(false)).ToArray();
        return new DatabaseMigrationResult
        {
            DatabaseCreated = !existed,
            IsUpToDate = !migrations.Except(before, StringComparer.Ordinal).Any(),
            AppliedMigrations = [.. after.Except(before, StringComparer.Ordinal)],
            TotalAppliedInDatabase = after.Length,
        };
    }
}
