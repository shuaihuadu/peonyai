// Copyright (c) ShuaiHua Du. All rights reserved.

namespace PeonyAI.Services;

/// <summary>提供本地宿主健康信息。</summary>
/// <param name="databasePath">数据库路径或不含凭据的 Provider 名称。</param>
public sealed class HostHealthService(string databasePath)
{
    /// <summary>获取宿主健康状态。</summary>
    /// <returns>宿主健康状态。</returns>
    public HostHealth GetHealth() => new("healthy", databasePath);
}
