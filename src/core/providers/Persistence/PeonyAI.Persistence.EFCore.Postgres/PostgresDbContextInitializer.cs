// Copyright (c) ShuaiHua Du. All rights reserved.

namespace PeonyAI.Persistence.EFCore.Postgres;

/// <summary>Postgres 场景下走 <see cref="M:Microsoft.EntityFrameworkCore.RelationalDatabaseFacadeExtensions.MigrateAsync(Microsoft.EntityFrameworkCore.Infrastructure.DatabaseFacade,System.Threading.CancellationToken)"/>（与 SqlServer 完全对称）。</summary>
internal sealed class PostgresDbContextInitializer : IDbContextInitializer
{
    public Task InitializeAsync(PeonyAIDbContext db, CancellationToken ct = default) => db.Database.MigrateAsync(ct);
}
