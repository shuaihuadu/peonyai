// Copyright (c) ShuaiHua Du. All rights reserved.

namespace PeonyAI.Persistence.EntityFrameworkCore;

/// <summary>保存用户自定义智能体配置，映射时复制技能数组以避免共享可变引用。</summary>
/// <param name="dbContextFactory">创建独立数据库上下文的工厂。</param>
internal sealed class UserDefinedAgentRepository(IPeonyAIDbContextFactory dbContextFactory) : IUserDefinedAgentRepository
{
    /// <inheritdoc />
    public async Task<IReadOnlyList<UserDefinedAgent>> ListUserDefinedAgentsAsync(CancellationToken cancellationToken = default)
    {
        await using PeonyAIDbContext context = dbContextFactory.Build();
        List<UserDefinedAgentEntity> entities = await context.Set<UserDefinedAgentEntity>().AsNoTracking()
            .OrderByDescending(row => row.UpdatedAt).ToListAsync(cancellationToken).ConfigureAwait(false);
        return entities.Select(ToModel).ToArray();
    }

    /// <inheritdoc />
    public async Task<UserDefinedAgent> UpsertUserDefinedAgentAsync(UserDefinedAgent agent, CancellationToken cancellationToken = default)
    {
        await using PeonyAIDbContext context = dbContextFactory.Build();
        UserDefinedAgentEntity? existing = await context.Set<UserDefinedAgentEntity>().AsTracking().SingleOrDefaultAsync(row => row.Id == agent.Id, cancellationToken).ConfigureAwait(false);
        UserDefinedAgentEntity entity = new()
        {
            Id = agent.Id, Name = agent.Name, Description = agent.Description, AccentColor = agent.AccentColor,
            ModelProviderId = agent.ModelProviderId, ModelId = agent.ModelId, Instructions = agent.Instructions,
            SkillIds = agent.SkillIds.ToArray(), UpdatedAt = DateTimeOffset.UtcNow,
        };
        if (existing is null)
        {
            context.Add(entity);
        }
        else
        {
            context.Entry(existing).CurrentValues.SetValues(entity);
        }

        await context.SaveChangesAsync(cancellationToken).ConfigureAwait(false);
        return ToModel(entity);
    }

    /// <inheritdoc />
    public async Task<bool> DeleteUserDefinedAgentAsync(string agentId, CancellationToken cancellationToken = default)
    {
        await using PeonyAIDbContext context = dbContextFactory.Build();
        return await context.Set<UserDefinedAgentEntity>().Where(row => row.Id == agentId).ExecuteDeleteAsync(cancellationToken).ConfigureAwait(false) > 0;
    }

    private static UserDefinedAgent ToModel(UserDefinedAgentEntity entity) =>
        new(entity.Id, entity.Name, entity.Description, entity.AccentColor, entity.ModelProviderId, entity.ModelId, entity.Instructions, entity.SkillIds.ToArray(), entity.UpdatedAt);
}
