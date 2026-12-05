// Copyright (c) ShuaiHua Du. All rights reserved.

using PeonyAI.Persistence.EFCore.DependencyInjection;
using Microsoft.EntityFrameworkCore.Diagnostics;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Options;

namespace PeonyAI.Persistence.EFCore.SqlServer.DependencyInjection;

/// <summary><see cref="IPeonyAIBuilder"/> 的 SqlServer Provider 唯一入口扩展。</summary>
public static class PeonyAIPersistenceEfCoreSqlServerServiceCollectionExtensions
{
    /// <summary>注册使用 SQL Server 的 EF Core 持久化服务。</summary>
    /// <param name="builder">PeonyAI Builder DSL 入口。</param>
    /// <param name="connectionString">SQL Server 连接字符串。</param>
    /// <param name="configure">可选的 <see cref="PersistenceOptions"/> 编程式追加配置。</param>
    /// <returns>供链式调用的 <paramref name="builder"/>。</returns>
    public static IPeonyAIBuilder UseSqlServer(this IPeonyAIBuilder builder, string connectionString, Action<PersistenceOptions>? configure = null)
    {
        ArgumentNullException.ThrowIfNull(builder);
        ArgumentException.ThrowIfNullOrWhiteSpace(connectionString);

        builder.Services.AddEfCorePersistenceBase();

        builder.Services.AddOptions<SqlServerPersistenceOptions>()
            .BindConfiguration("PeonyAI:Persistence:SqlServer")
            .ValidateDataAnnotations()
            .ValidateOnStart();

        // 连接字符串单一来源：UseSqlServer(connectionString) 同时透传给 DbContextOptionsBuilder 与
        // PersistenceOptions.ConnectionString，避免出现两处独立配置键相互漂移。
        builder.Services.Configure<PersistenceOptions>(o => o.ConnectionString = connectionString);

        if (configure is not null)
        {
            builder.Services.PostConfigure(configure);
        }

        builder.Services.AddDbContext<PeonyAIDbContext>((sp, options) =>
        {
            PersistenceOptions persistenceOptions = sp.GetRequiredService<IOptions<PersistenceOptions>>().Value;
            SqlServerPersistenceOptions sqlServerOptions = sp.GetRequiredService<IOptions<SqlServerPersistenceOptions>>().Value;

            options
                .UseSqlServer(connectionString, sql => sql
                    .MigrationsAssembly("PeonyAI.Persistence.EFCore.SqlServer")
                    .EnableRetryOnFailure(
                        sqlServerOptions.MaxRetryCount,
                        TimeSpan.FromSeconds(sqlServerOptions.MaxRetryDelaySeconds),
                        errorNumbersToAdd: null)
                    .CommandTimeout(persistenceOptions.CommandTimeoutSeconds))
                .AddInterceptors(sp.GetServices<ISaveChangesInterceptor>())
                .ReplaceService<IModelCustomizer, SqlServerModelCustomizer>();
        });

        builder.Services.AddSingleton<IDbContextInitializer, SqlServerDbContextInitializer>();

        return builder;
    }
}
