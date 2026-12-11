// Copyright (c) ShuaiHua Du. All rights reserved.

using Microsoft.Extensions.DependencyInjection.Extensions;

namespace PeonyAI.Persistence.EntityFrameworkCore.PostgreSql;

/// <summary>注册 PostgreSQL 工作区持久化。</summary>
internal static class PostgreSqlServiceCollectionExtensions
{
    /// <summary>注册 PostgreSQL 上下文工厂、迁移器和领域仓储。</summary>
    /// <param name="services">服务集合。</param>
    /// <param name="connectionString">PostgreSQL 连接字符串，不写入应用设置。</param>
    /// <returns>服务集合；数据库迁移和种子初始化须在启动时显式执行。</returns>
    internal static IServiceCollection AddPeonyAIPostgreSqlStorage(this IServiceCollection services, string connectionString)
    {
        ArgumentNullException.ThrowIfNull(services);
        ArgumentException.ThrowIfNullOrWhiteSpace(connectionString);
        NpgsqlConnectionStringBuilder settings;
        try
        {
            settings = new NpgsqlConnectionStringBuilder(connectionString);
        }
        catch (ArgumentException)
        {
            throw new InvalidOperationException("The PostgreSQL connection string is invalid.");
        }

        if (string.IsNullOrWhiteSpace(settings.Host) || string.IsNullOrWhiteSpace(settings.Database))
        {
            throw new InvalidOperationException("PostgreSQL requires an explicit host and database.");
        }

        services.AddDbContextFactory<PostgreSqlWorkspaceContext>(options => options.UseNpgsql(connectionString));
        services.TryAddSingleton<IPeonyAIDbContextFactory, PostgreSqlDbContextFactory>();
        return services.AddEntityFrameworkRepositories();
    }
}
