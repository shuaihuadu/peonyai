// Copyright (c) ShuaiHua Du. All rights reserved.

namespace PeonyAI.Endpoints.Requests;

/// <summary>
/// 表示切换启用状态的通用请求体。
/// </summary>
/// <param name="Enabled">获取目标启用状态。</param>
public sealed record ToggleEnabledRequest(bool Enabled);
