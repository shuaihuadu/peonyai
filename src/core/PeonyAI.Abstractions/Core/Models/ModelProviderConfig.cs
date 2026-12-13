// Copyright (c) ShuaiHua Du. All rights reserved.

namespace PeonyAI;

/// <summary>
/// 表示已配置的模型提供方元数据（不包含敏感密钥）。
/// </summary>
/// <param name="Id">获取模型提供方唯一标识。</param>
/// <param name="Name">获取展示名称。</param>
/// <param name="ApiFormat">获取协议类型。</param>
/// <param name="BaseUrl">获取自定义服务端点地址。</param>
/// <param name="DefaultModel">获取默认模型名称。</param>
/// <param name="Enabled">获取是否启用该提供方。</param>
/// <param name="UpdatedAt">获取最后更新时间。</param>
public sealed record ModelProviderConfig(
    string Id,
    string Name,
    ModelApiFormat ApiFormat,
    string? BaseUrl,
    string DefaultModel,
    bool Enabled,
    DateTimeOffset UpdatedAt)
{
    /// <summary>
    /// 获取端点规则类型。
    /// </summary>
    public ModelEndpointType EndpointType { get; init; }

    /// <summary>
    /// 获取认证方式。
    /// </summary>
    public ModelAuthenticationMethod AuthenticationMethod { get; init; }

    /// <summary>
    /// 获取 Entra ID 租户标识。
    /// </summary>
    public string? TenantId { get; init; }

    /// <summary>
    /// 获取 Azure CLI 用于选择登录账号的订阅标识。
    /// </summary>
    public string? SubscriptionId { get; init; }

    /// <summary>
    /// 获取 Entra ID 应用标识。
    /// </summary>
    public string? ClientId { get; init; }
}
