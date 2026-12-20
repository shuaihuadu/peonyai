// Copyright (c) ShuaiHua Du. All rights reserved.

namespace PeonyAI;

/// <summary>
/// 表示当前本地宿主监听地址与内部认证令牌，供外部智能体运行时接入本地协议桥接端点使用。
/// </summary>
/// <param name="BaseUrl">本地宿主根地址（例如 <c>http://127.0.0.1:19900</c>）。</param>
/// <param name="HostToken">可选的宿主鉴权令牌（对应 <c>PEONYAI_HOST_TOKEN</c>）。</param>
public sealed record HostRuntimeEndpoint(string BaseUrl, string? HostToken)
{
    private readonly Func<string>? _resolveBaseUrl;

    /// <summary>使用监听完成后才能确定的宿主地址。</summary>
    /// <param name="resolveBaseUrl">读取已绑定地址的委托。</param>
    /// <param name="hostToken">可选的宿主鉴权令牌。</param>
    public HostRuntimeEndpoint(Func<string> resolveBaseUrl, string? hostToken)
        : this(string.Empty, hostToken)
    {
        this._resolveBaseUrl = resolveBaseUrl;
    }

    /// <summary>获取或设置本地宿主根地址。</summary>
    public string BaseUrl
    {
        get => this._resolveBaseUrl?.Invoke() ?? field;
        init => field = value;
    } = BaseUrl;
}
