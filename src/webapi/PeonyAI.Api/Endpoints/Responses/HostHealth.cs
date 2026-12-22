// Copyright (c) ShuaiHua Du. All rights reserved.

namespace PeonyAI.Services;

/// <summary>宿主健康状态。</summary>
/// <param name="Status">运行状态。</param>
/// <param name="Database">数据库路径。</param>
public sealed record HostHealth(string Status, string Database);
