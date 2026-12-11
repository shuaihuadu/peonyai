// Copyright (c) ShuaiHua Du. All rights reserved.

namespace PeonyAI.Persistence.EntityFrameworkCore;

/// <summary>为迁移宿主提供模块种子数据初始化。</summary>
public interface IDatabaseSeedDataContributor
{
    /// <summary>初始化当前模块拥有的种子数据，不覆盖已有用户数据。</summary>
    /// <param name="cancellationToken">取消令牌。</param>
    /// <returns>初始化任务。</returns>
    Task SeedAsync(CancellationToken cancellationToken = default);
}
