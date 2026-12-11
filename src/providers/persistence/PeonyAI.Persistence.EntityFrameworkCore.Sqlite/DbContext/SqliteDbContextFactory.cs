// Copyright (c) ShuaiHua Du. All rights reserved.

namespace PeonyAI.Persistence.EntityFrameworkCore.Sqlite;

/// <summary>创建 SQLite 工作区数据库上下文。</summary>
/// <param name="innerFactory">EF Core 内置 SQLite 上下文工厂。</param>
internal sealed class SqliteDbContextFactory(IDbContextFactory<SqliteWorkspaceContext> innerFactory) : IPeonyAIDbContextFactory
{
    /// <inheritdoc />
    public PeonyAIDbContext Build() => innerFactory.CreateDbContext();
}
