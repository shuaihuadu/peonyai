// Copyright (c) ShuaiHua Du. All rights reserved.

using Microsoft.EntityFrameworkCore;

namespace PeonyAI.Migrator;

internal sealed class WorkspaceSeedDataContributor(IPeonyAIDbContextFactory contextFactory) : IDatabaseSeedDataContributor
{
    public async Task SeedAsync(CancellationToken cancellationToken = default)
    {
        cancellationToken.ThrowIfCancellationRequested();
        await using PeonyAIDbContext context = contextFactory.Build();
        if (!await context.Profiles.AnyAsync(cancellationToken).ConfigureAwait(false))
        {
            context.Add(SeedingData.CreateDefaultProfile());
        }

        if (!await context.SkillPaths.AnyAsync(cancellationToken).ConfigureAwait(false))
        {
            context.Add(SeedingData.CreateDefaultSkillPath());
        }

        if (context.ChangeTracker.HasChanges())
        {
            await context.SaveChangesAsync(cancellationToken).ConfigureAwait(false);
        }
    }
}
