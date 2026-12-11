// Copyright (c) ShuaiHua Du. All rights reserved.

namespace PeonyAI.Persistence.EntityFrameworkCore.PostgreSql;

/// <summary>创建 PostgreSQL 工作区数据库上下文。</summary>
/// <param name="innerFactory">EF Core 内置 PostgreSQL 上下文工厂。</param>
internal sealed class PostgreSqlDbContextFactory(IDbContextFactory<PostgreSqlWorkspaceContext> innerFactory) : IPeonyAIDbContextFactory
{
    /// <inheritdoc />
    public PeonyAIDbContext Build() => innerFactory.CreateDbContext();
}
