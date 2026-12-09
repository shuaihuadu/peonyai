// Copyright (c) ShuaiHua Du. All rights reserved.

using Microsoft.EntityFrameworkCore;

namespace PeonyAI;

internal sealed class PostgreSqlWorkspaceContext : WorkspaceDbContext
{
    protected override void OnConfiguring(DbContextOptionsBuilder optionsBuilder) =>
        optionsBuilder.UseNpgsql(this.ConnectionString ?? "Host=localhost;Database=peonyai_design");
}