// Copyright (c) ShuaiHua Du. All rights reserved.

using Microsoft.Extensions.DependencyInjection.Extensions;

namespace PeonyAI.Persistence.EntityFrameworkCore.SqlServer;

/// <summary>注册 SQL Server 工作区持久化，数据库须支持原生 json 类型。</summary>
internal static class SqlServerServiceCollectionExtensions
{
    /// <summary>注册 SQL Server 上下文工厂、迁移器和领域仓储。</summary>
    /// <param name="services">服务集合。</param>
    /// <param name="connectionString">SQL Server 连接字符串，不写入应用设置。</param>
    /// <returns>服务集合；数据库迁移和种子初始化须在启动时显式执行。</returns>
    internal static IServiceCollection AddPeonyAISqlServerStorage(this IServiceCollection services, string connectionString)
    {
        ArgumentNullException.ThrowIfNull(services);
        ArgumentException.ThrowIfNullOrWhiteSpace(connectionString);
        SqlConnectionStringBuilder settings;
        try
        {
            settings = new SqlConnectionStringBuilder(connectionString);
        }
        catch (ArgumentException)
        {
            throw new InvalidOperationException("The SQL Server connection string is invalid.");
        }

        if (string.IsNullOrWhiteSpace(settings.DataSource) || string.IsNullOrWhiteSpace(settings.InitialCatalog))
        {
            throw new InvalidOperationException("SQL Server requires an explicit server and database.");
        }

        services.AddDbContextFactory<SqlServerWorkspaceContext>(options => options.UseSqlServer(connectionString));
        services.TryAddSingleton<IPeonyAIDbContextFactory, SqlServerDbContextFactory>();
        return services.AddEntityFrameworkRepositories();
    }
}
