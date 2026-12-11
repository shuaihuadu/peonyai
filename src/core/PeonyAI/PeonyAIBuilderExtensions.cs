// Copyright (c) ShuaiHua Du. All rights reserved.

using PeonyAI.Persistence.EntityFrameworkCore.PostgreSql;
using PeonyAI.Persistence.EntityFrameworkCore.Sqlite;
using PeonyAI.Persistence.EntityFrameworkCore.SqlServer;

namespace PeonyAI;

/// <summary>提供 Peony AI 模块的构建器扩展方法，由核心组装工程统一选择并装配具体基础设施提供程序。</summary>
public static class PeonyAIBuilderExtensions
{
    /// <summary>按宿主配置选择 SQLite、SQL Server 或 PostgreSQL 并注册持久化仓储与迁移器。</summary>
    /// <param name="builder">Peony AI 服务构建器。</param>
    /// <param name="defaultSqlitePath">使用 SQLite 提供程序时的默认数据库文件路径。</param>
    /// <returns>传入的构建器，便于链式配置。</returns>
    public static PeonyAIBuilder UsePersistence(this PeonyAIBuilder builder, string? defaultSqlitePath = null)
    {
        ArgumentNullException.ThrowIfNull(builder);

        string provider = builder.Configuration["PEONYAI_DATABASE_PROVIDER"]
            ?? builder.Configuration["PeonyAI:Database:Provider"]
            ?? "Sqlite";
        string? connectionString = builder.Configuration["PEONYAI_DATABASE_CONNECTION_STRING"]
            ?? builder.Configuration["PeonyAI:Database:ConnectionString"];
        string normalizedProvider = provider.ToLowerInvariant();

        _ = normalizedProvider switch
        {
            "sqlite" => builder.Services.AddPeonyAISqliteStorage(
                defaultSqlitePath ?? throw new InvalidOperationException("SQLite requires a database file path.")),
            "sqlserver" => builder.Services.AddPeonyAISqlServerStorage(
                connectionString ?? throw new InvalidOperationException("SQL Server requires a database connection string.")),
            "postgresql" => builder.Services.AddPeonyAIPostgreSqlStorage(
                connectionString ?? throw new InvalidOperationException("PostgreSQL requires a database connection string.")),
            _ => throw new InvalidOperationException("Unsupported workspace database provider."),
        };

        return builder;
    }
}
