// Copyright (c) ShuaiHua Du. All rights reserved.

namespace PeonyAI.Migrator;

internal sealed class PeonyAgentSeedDataContributor(IUserDefinedAgentRepository agents) : IDatabaseSeedDataContributor
{
    public async Task SeedAsync(CancellationToken cancellationToken = default)
    {
        cancellationToken.ThrowIfCancellationRequested();
        UserDefinedAgent defaultDefinition = SeedingData.CreateDefaultPeony();
        IReadOnlyList<UserDefinedAgent> definitions = await agents.ListUserDefinedAgentsAsync(cancellationToken).ConfigureAwait(false);
        if (!definitions.Any(agent => string.Equals(agent.Id, defaultDefinition.Id, StringComparison.OrdinalIgnoreCase)))
        {
            await agents.UpsertUserDefinedAgentAsync(defaultDefinition, cancellationToken).ConfigureAwait(false);
        }
    }
}
