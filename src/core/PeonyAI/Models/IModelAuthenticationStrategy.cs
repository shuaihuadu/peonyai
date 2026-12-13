// Copyright (c) ShuaiHua Du. All rights reserved.

namespace PeonyAI;

/// <summary>独立于模型协议解析显式认证。</summary>
public interface IModelAuthenticationStrategy
{
    /// <summary>获取支持的认证方式。</summary>
    ModelAuthenticationMethod AuthenticationMethod { get; }

    /// <summary>创建按请求认证的上下文。</summary>
    /// <param name="config">非敏感配置。</param>
    /// <param name="secret">进程内凭据。</param>
    /// <returns>认证上下文。</returns>
    ModelAuthentication Resolve(ModelProviderConfig config, string? secret);

    /// <summary>失效指定配置的凭据缓存。</summary>
    /// <param name="providerId">配置标识。</param>
    void Invalidate(string providerId) { }
}
