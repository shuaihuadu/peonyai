// Copyright (c) ShuaiHua Du. All rights reserved.

namespace PeonyAI.Models;

/// <summary>
/// 表示当前本地宿主监听地址与内部认证令牌，供外部智能体运行时接入本地协议桥接端点使用。
/// </summary>
/// <param name="BaseUrl">本地宿主根地址（例如 <c>http://127.0.0.1:7845</c>）。</param>
/// <param name="HostToken">可选的宿主鉴权令牌（对应 <c>PEONYAI_HOST_TOKEN</c>）。</param>
public sealed record HostRuntimeEndpoint(string BaseUrl, string? HostToken);
