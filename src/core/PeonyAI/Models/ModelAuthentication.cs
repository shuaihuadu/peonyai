// Copyright (c) ShuaiHua Du. All rights reserved.

namespace PeonyAI;

/// <summary>为每个实际请求应用认证，支持令牌刷新和重新签名。</summary>
public abstract class ModelAuthentication
{
    /// <summary>获取 SDK 明确要求的 API Key，仅用于进程内适配。</summary>
    public virtual string? ApiKey => null;

    /// <summary>应用请求认证。</summary>
    /// <param name="request">即将发送的请求。</param>
    /// <param name="cancellationToken">取消令牌。</param>
    /// <returns>异步认证操作。</returns>
    public abstract ValueTask AuthenticateAsync(HttpRequestMessage request, CancellationToken cancellationToken);
}
