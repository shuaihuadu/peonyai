// Copyright (c) ShuaiHua Du. All rights reserved.

namespace PeonyAI.Persistence.EntityFrameworkCore;

/// <summary>定义持久化上下文的创建契约。</summary>
public interface IPeonyAIDbContextFactory
{
    /// <summary>创建新的持久化上下文，由调用方负责释放。</summary>
    /// <returns>新的 <see cref="PeonyAIDbContext"/> 实例。</returns>
    PeonyAIDbContext Build();
}
