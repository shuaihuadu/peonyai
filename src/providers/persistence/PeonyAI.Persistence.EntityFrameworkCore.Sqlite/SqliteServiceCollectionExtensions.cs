// Copyright (c) ShuaiHua Du. All rights reserved.

using Microsoft.Extensions.DependencyInjection.Extensions;

namespace PeonyAI.Persistence.EntityFrameworkCore.Sqlite;

/// <summary>注册 SQLite 工作区持久化。</summary>
internal static class SqliteServiceCollectionExtensions
{
    /// <summary>配置文件连接和外键检查，注册上下文工厂、迁移器与仓储。</summary>
    /// <param name="services">服务集合。</param>
    /// <param name="path">SQLite 数据库文件路径。</param>
    /// <returns>服务集合；数据库迁移和种子初始化须在启动时显式执行。</returns>
    internal static IServiceCollection AddPeonyAISqliteStorage(this IServiceCollection services, string path)
    {
        ArgumentNullException.ThrowIfNull(services);
        ArgumentException.ThrowIfNullOrWhiteSpace(path);
        string fullPath = Path.GetFullPath(path);
        Directory.CreateDirectory(Path.GetDirectoryName(fullPath)!);
        string connectionString = new SqliteConnectionStringBuilder { DataSource = fullPath, ForeignKeys = true }.ToString();
        services.AddDbContextFactory<SqliteWorkspaceContext>(options => options.UseSqlite(connectionString));
        services.TryAddSingleton<IPeonyAIDbContextFactory, SqliteDbContextFactory>();
        return services.AddEntityFrameworkRepositories();
    }
}
