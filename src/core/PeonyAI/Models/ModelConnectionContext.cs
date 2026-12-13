// Copyright (c) ShuaiHua Du. All rights reserved.

namespace PeonyAI;

/// <summary>仅在进程内使用的已解析连接，不用于持久化或 HTTP 响应。</summary>
/// <param name="Config">非敏感模型配置。</param>
/// <param name="Endpoint">SDK 的基础地址。</param>
/// <param name="Authentication">按请求执行的认证。</param>
public sealed record ModelConnectionContext(ModelProviderConfig Config, Uri Endpoint, ModelAuthentication Authentication)
{
    /// <summary>创建应用统一认证的 HTTP 客户端。</summary>
    /// <param name="factory">HTTP 客户端工厂。</param>
    /// <param name="name">协议客户端名称。</param>
    /// <returns>由调用者释放的客户端。</returns>
    public HttpClient CreateHttpClient(IHttpClientFactory factory, string name)
    {
        ModelAuthenticationHandler? handler = new(factory.CreateClient(name), this.Endpoint, this.Authentication);
        try
        {
            HttpClient client = new(handler) { Timeout = Timeout.InfiniteTimeSpan };
            handler = null;
            return client;
        }
        finally { handler?.Dispose(); }
    }
}
