// Copyright (c) ShuaiHua Du. All rights reserved.

namespace PeonyAI.Storage;

/// <summary>用户身份档案仓储契约。</summary>
public interface IProfileRepository
{
    /// <inheritdoc cref="PeonySqliteStore.ListProfilesAsync" />
    Task<IReadOnlyList<UserProfile>> ListProfilesAsync(CancellationToken cancellationToken = default);

    /// <inheritdoc cref="PeonySqliteStore.UpsertProfileAsync" />
    Task<UserProfile> UpsertProfileAsync(UserProfile profile, CancellationToken cancellationToken = default);
}
