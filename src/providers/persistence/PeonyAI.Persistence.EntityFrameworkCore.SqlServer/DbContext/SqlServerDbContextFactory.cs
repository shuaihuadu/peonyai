// Copyright (c) ShuaiHua Du. All rights reserved.

namespace PeonyAI.Persistence.EntityFrameworkCore.SqlServer;

/// <summary>创建 SQL Server 工作区数据库上下文。</summary>
/// <param name="innerFactory">EF Core 内置 SQL Server 上下文工厂。</param>
internal sealed class SqlServerDbContextFactory(IDbContextFactory<SqlServerWorkspaceContext> innerFactory) : IPeonyAIDbContextFactory
{
    /// <inheritdoc />
    public PeonyAIDbContext Build() => innerFactory.CreateDbContext();
}
