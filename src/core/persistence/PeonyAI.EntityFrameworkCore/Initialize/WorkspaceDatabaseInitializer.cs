// Copyright (c) ShuaiHua Du. All rights reserved.

namespace PeonyAI.EntityFrameworkCore;

/// <summary>为 EF 官方种子回调提供同步和异步初始化，仅向空表写入默认记录。</summary>
internal static class WorkspaceDatabaseInitializer
{
    /// <summary>通过同步种子回调初始化默认记录，不覆盖已有用户数据。</summary>
    /// <param name="context">执行种子回调的数据库上下文。</param>
    internal static void Seed(DbContext context)
    {
        bool seeded = false;
        if (!context.Set<UserProfileEntity>().Any())
        {
            context.Add(SeedingData.CreateDefaultProfile());
            seeded = true;
        }

        if (!context.Set<SkillPathEntity>().Any())
        {
            context.Add(SeedingData.CreateDefaultSkillPath());
            seeded = true;
        }

        if (seeded)
        {
            context.SaveChanges();
        }
    }

    /// <summary>通过异步种子回调初始化默认记录，不覆盖已有用户数据。</summary>
    /// <param name="context">执行种子回调的数据库上下文。</param>
    /// <param name="cancellationToken">取消标记。</param>
    /// <returns>表示默认记录初始化操作的任务。</returns>
    internal static async Task SeedAsync(DbContext context, CancellationToken cancellationToken)
    {
        bool seeded = false;
        if (!await context.Set<UserProfileEntity>().AnyAsync(cancellationToken).ConfigureAwait(false))
        {
            context.Add(SeedingData.CreateDefaultProfile());
            seeded = true;
        }

        if (!await context.Set<SkillPathEntity>().AnyAsync(cancellationToken).ConfigureAwait(false))
        {
            context.Add(SeedingData.CreateDefaultSkillPath());
            seeded = true;
        }

        if (seeded)
        {
            await context.SaveChangesAsync(cancellationToken).ConfigureAwait(false);
        }
    }
}
