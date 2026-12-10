// Copyright (c) ShuaiHua Du. All rights reserved.

namespace PeonyAI.EntityFrameworkCore;

/// <summary>基于 EF Core <see cref="IDbContextFactory{TContext}"/> 的上下文工厂适配器。</summary>
/// <typeparam name="TContext">具体数据库提供程序的上下文类型。</typeparam>
/// <param name="innerFactory">EF Core 内置上下文工厂。</param>
internal sealed class PeonyAIDbContextFactory<TContext>(IDbContextFactory<TContext> innerFactory) : IPeonyAIDbContextFactory
    where TContext : PeonyAIDbContext
{
    /// <inheritdoc />
    public PeonyAIDbContext Build() => innerFactory.CreateDbContext();
}
