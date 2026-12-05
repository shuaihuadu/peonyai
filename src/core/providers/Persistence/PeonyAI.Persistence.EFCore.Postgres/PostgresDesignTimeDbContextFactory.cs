// Copyright (c) ShuaiHua Du. All rights reserved.

namespace PeonyAI.Persistence.EFCore.Postgres;

/// <summary>
/// 为 EF Core CLI 创建 Postgres 设计时数据库上下文。
/// </summary>
public sealed class PostgresDesignTimeDbContextFactory : IDesignTimeDbContextFactory<PeonyAIDbContext>
{
    /// <inheritdoc />
    public PeonyAIDbContext CreateDbContext(string[] args)
    {
        DbContextOptionsBuilder<PeonyAIDbContext> optionsBuilder = new();

        optionsBuilder.UseNpgsql(
            "Host=localhost;Port=5432;Database=peonyai_design;Username=postgres;Password=postgres",
            npgsql => npgsql.MigrationsAssembly("PeonyAI.Persistence.EFCore.Postgres"))
            .UseSnakeCaseNamingConvention()
            .ReplaceService<IModelCustomizer, PostgresModelCustomizer>();

        return new PeonyAIDbContext(optionsBuilder.Options);
    }
}