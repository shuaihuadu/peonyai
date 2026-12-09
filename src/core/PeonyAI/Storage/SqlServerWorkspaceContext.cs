// Copyright (c) ShuaiHua Du. All rights reserved.

using Microsoft.EntityFrameworkCore;

namespace PeonyAI;

internal sealed class SqlServerWorkspaceContext : WorkspaceDbContext
{
    protected override void OnConfiguring(DbContextOptionsBuilder optionsBuilder) =>
        optionsBuilder.UseSqlServer(this.ConnectionString ?? "Server=(localdb)\\MSSQLLocalDB;Database=PeonyAIDesign;Integrated Security=True");
}