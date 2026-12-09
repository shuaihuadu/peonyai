// Copyright (c) ShuaiHua Du. All rights reserved.

using Microsoft.EntityFrameworkCore;

namespace PeonyAI;

internal sealed class SqliteWorkspaceContext : WorkspaceDbContext
{
    protected override void OnConfiguring(DbContextOptionsBuilder optionsBuilder) =>
        optionsBuilder.UseSqlite(this.ConnectionString ?? "Data Source=:memory:");
}