// Copyright (c) ShuaiHua Du. All rights reserved.

namespace PeonyAI.Endpoints.Requests;

/// <summary>
/// 表示向本地宿主进程内存同步模型提供方密钥的请求体。
/// </summary>
/// <param name="Secret">获取模型 API Key 或 Entra ID 客户端密钥。</param>
public sealed record SetModelSecretRequest(string? Secret);
