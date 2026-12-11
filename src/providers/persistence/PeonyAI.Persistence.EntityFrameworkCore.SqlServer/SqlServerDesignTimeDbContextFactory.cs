// Copyright (c) ShuaiHua Du. All rights reserved.

namespace PeonyAI.Persistence.EntityFrameworkCore.SqlServer;

/// <summary>为 EF CLI 提供 SQL Server 上下文，连接可由 CLI 传入。</summary>
public sealed class SqlServerDesignTimeDbContextFactory : IDesignTimeDbContextFactory<SqlServerWorkspaceContext>
{
    /// <inheritdoc />
    public SqlServerWorkspaceContext CreateDbContext(string[] args)
    {
        string connectionString = args.Length > 0 ? args[0] : "Server=localhost;Database=peonyai_design;Integrated Security=True;TrustServerCertificate=True";
        return new SqlServerWorkspaceContext(new DbContextOptionsBuilder<SqlServerWorkspaceContext>().UseSqlServer(connectionString).Options);
    }
}
