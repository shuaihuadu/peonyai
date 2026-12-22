// Copyright (c) ShuaiHua Du. All rights reserved.

namespace PeonyAI;

/// <summary>
/// 表示模型提供方的显式认证方式。
/// </summary>
public enum ModelAuthenticationMethod
{
    /// <summary>
    /// 使用服务密钥。
    /// </summary>
    ApiKey = 0,

    /// <summary>
    /// 复用 Azure CLI 的登录身份。
    /// </summary>
    AzureCli = 1,

    /// <summary>
    /// 使用 Entra ID 服务主体的客户端密钥。
    /// </summary>
    ClientSecret = 2,

    /// <summary>
    /// 明确不发送身份凭据，仅适用于自定义端点。
    /// </summary>
    None = 3,

    /// <summary>
    /// 使用 Azure SDK 从宿主环境选择可用的身份凭据。
    /// </summary>
    DefaultAzureCredential = 4,
}
