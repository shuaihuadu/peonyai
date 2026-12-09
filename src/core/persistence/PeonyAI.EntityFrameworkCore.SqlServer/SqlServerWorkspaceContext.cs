// Copyright (c) ShuaiHua Du. All rights reserved.

using Microsoft.Data.SqlClient;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace PeonyAI;

/// <summary>提供 SQL Server 工作区连接与路径索引。</summary>
public sealed class SqlServerWorkspaceContext : WorkspaceDbContext
{
    private string ConnectionString { get; init; } = "Server=(localdb)\\MSSQLLocalDB;Database=PeonyAIDesign;Integrated Security=True";

    /// <summary>为配置的 SQL Server 数据库创建工作区仓储。</summary>
    public static EntityFrameworkWorkspaceStore CreateStore(string connectionString)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(connectionString);
        return new EntityFrameworkWorkspaceStore(() => new SqlServerWorkspaceContext { ConnectionString = connectionString }, "SqlServer");
    }

    /// <inheritdoc />
    protected override void OnConfiguring(DbContextOptionsBuilder optionsBuilder) =>
        optionsBuilder.UseSqlServer(this.ConnectionString);

    /// <inheritdoc />
    protected override bool IsWriteConflict(Exception exception) => exception is SqlException { Number: 1205 or 2601 or 2627 };

    /// <inheritdoc />
    protected override void ConfigurePaths<TEntity>(EntityTypeBuilder<TEntity> entity)
    {
        entity.Property<string>("Path").UseCollation("Latin1_General_100_BIN2");
        entity.Property<byte[]>("PathHash").HasColumnType("binary(32)").HasComputedColumnSql("CONVERT(binary(32), HASHBYTES('SHA2_256', [path]))", stored: true);
        entity.HasIndex("PathHash").IsUnique();
    }
}
