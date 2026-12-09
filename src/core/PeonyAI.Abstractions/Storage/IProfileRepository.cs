// Copyright (c) ShuaiHua Du. All rights reserved.

namespace PeonyAI;

/// <summary>用户身份档案仓储契约。</summary>
public interface IProfileRepository
{
    /// <summary>列出所有本地用户信息。</summary>
    /// <param name="cancellationToken">取消令牌。</param>
    /// <returns>用户信息列表。</returns>
    Task<IReadOnlyList<UserProfile>> ListProfilesAsync(CancellationToken cancellationToken = default);

    /// <summary>新增或更新本地用户信息。</summary>
    /// <param name="profile">用户信息。</param>
    /// <param name="cancellationToken">取消令牌。</param>
    /// <returns>保存后的用户信息。</returns>
    Task<UserProfile> UpsertProfileAsync(UserProfile profile, CancellationToken cancellationToken = default);
}
