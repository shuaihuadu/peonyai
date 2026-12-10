// Copyright (c) ShuaiHua Du. All rights reserved.

namespace PeonyAI;

/// <summary>定义数据库架构迁移与初始化契约。</summary>
public interface IDatabaseMigrator
{
    /// <summary>应用待执行的迁移并触发种子数据初始化。</summary>
    /// <param name="cancellationToken">取消令牌。</param>
    /// <returns>本次迁移结果摘要。</returns>
    Task<DatabaseMigrationResult> MigrateAsync(CancellationToken cancellationToken = default);
}
