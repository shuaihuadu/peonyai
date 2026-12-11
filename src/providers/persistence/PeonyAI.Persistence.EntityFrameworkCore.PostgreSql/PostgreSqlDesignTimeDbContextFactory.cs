// Copyright (c) ShuaiHua Du. All rights reserved.

namespace PeonyAI.Persistence.EntityFrameworkCore.PostgreSql;

/// <summary>为 EF CLI 提供 PostgreSQL 上下文，连接可由 CLI 传入。</summary>
public sealed class PostgreSqlDesignTimeDbContextFactory : IDesignTimeDbContextFactory<PostgreSqlWorkspaceContext>
{
    /// <inheritdoc />
    public PostgreSqlWorkspaceContext CreateDbContext(string[] args)
    {
        string connectionString = args.Length > 0 ? args[0] : "Host=localhost;Database=peonyai_design";
        return new PostgreSqlWorkspaceContext(new DbContextOptionsBuilder<PostgreSqlWorkspaceContext>().UseNpgsql(connectionString).Options);
    }
}
