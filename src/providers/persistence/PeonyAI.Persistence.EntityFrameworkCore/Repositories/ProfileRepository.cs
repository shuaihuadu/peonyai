// Copyright (c) ShuaiHua Du. All rights reserved.

namespace PeonyAI.Persistence.EntityFrameworkCore;

/// <summary>持久化本机用户资料，支持原子批量保存。</summary>
/// <param name="dbContextFactory">创建独立数据库上下文的工厂。</param>
internal sealed class ProfileRepository(IPeonyAIDbContextFactory dbContextFactory) : IProfileRepository
{
    /// <inheritdoc />
    public async Task<IReadOnlyList<UserProfile>> ListProfilesAsync(CancellationToken cancellationToken = default)
    {
        await using PeonyAIDbContext context = dbContextFactory.Build();
        List<UserProfileEntity> entities = await context.Set<UserProfileEntity>().AsNoTracking()
            .OrderByDescending(row => row.IsActive).ThenByDescending(row => row.UpdatedAt)
            .ToListAsync(cancellationToken).ConfigureAwait(false);
        return entities.Select(ToModel).ToArray();
    }

    /// <inheritdoc />
    public async Task<UserProfile> UpsertProfileAsync(UserProfile profile, CancellationToken cancellationToken = default)
    {
        IReadOnlyList<UserProfile> saved = await this.UpsertProfilesAsync([profile with { UpdatedAt = DateTimeOffset.UtcNow }], cancellationToken).ConfigureAwait(false);
        return saved[0];
    }

    /// <inheritdoc />
    public async Task<IReadOnlyList<UserProfile>> UpsertProfilesAsync(IReadOnlyList<UserProfile> profiles, CancellationToken cancellationToken = default)
    {
        await using PeonyAIDbContext context = dbContextFactory.Build();
        List<UserProfile> saved = [];
        foreach (UserProfile profile in profiles)
        {
            UserProfileEntity? existing = await context.Set<UserProfileEntity>().AsTracking().SingleOrDefaultAsync(row => row.Id == profile.Id, cancellationToken).ConfigureAwait(false);
            UserProfileEntity entity = new()
            {
                Id = profile.Id, Name = profile.Name, Role = profile.Role, Tone = profile.Tone, Bio = profile.Bio,
                IsActive = profile.IsActive, UpdatedAt = profile.UpdatedAt,
            };
            if (existing is null)
            {
                context.Add(entity);
            }
            else
            {
                context.Entry(existing).CurrentValues.SetValues(entity);
            }

            saved.Add(ToModel(entity));
        }

        await context.SaveChangesAsync(cancellationToken).ConfigureAwait(false);
        return saved;
    }

    private static UserProfile ToModel(UserProfileEntity entity) =>
        new(entity.Id, entity.Name, entity.Role, entity.Tone, entity.Bio, entity.IsActive, entity.UpdatedAt);
}
