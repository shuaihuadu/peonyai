// Copyright (c) ShuaiHua Du. All rights reserved.

namespace PeonyAI.Persistence.EntityFrameworkCore.Sqlite;

/// <summary>为 EF CLI 提供 SQLite 上下文，不初始化种子或执行迁移。</summary>
public sealed class SqliteDesignTimeDbContextFactory : IDesignTimeDbContextFactory<SqliteWorkspaceContext>
{
    /// <inheritdoc />
    public SqliteWorkspaceContext CreateDbContext(string[] args)
    {
        string connectionString = args.Length > 0 ? args[0] : "Data Source=peonyai-design.db";
        return new SqliteWorkspaceContext(new DbContextOptionsBuilder<SqliteWorkspaceContext>().UseSqlite(connectionString).Options);
    }
}
