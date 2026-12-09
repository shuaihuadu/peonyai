// Copyright (c) ShuaiHua Du. All rights reserved.

namespace PeonyAI.Services;

/// <summary>提供本地宿主健康信息。</summary>
/// <param name="store">本地存储。</param>
public sealed class HostHealthService(IWorkspaceStore store)
{
    /// <summary>获取宿主健康状态。</summary>
    /// <returns>宿主健康状态。</returns>
    public HostHealth GetHealth() => new("healthy", store.DatabasePath);
}