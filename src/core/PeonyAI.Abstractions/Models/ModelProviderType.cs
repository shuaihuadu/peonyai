// Copyright (c) ShuaiHua Du. All rights reserved.

namespace PeonyAI.Abstractions.Models;

/// <summary>
/// 表示模型提供方使用的协议类型。
/// </summary>
public enum ModelProviderType
{
    /// <summary>
    /// OpenAI Chat Completion 官方协议。
    /// </summary>
    OpenAIChatCompletion = 0,

    /// <summary>
    /// Anthropic Claude Messages 协议。
    /// </summary>
    ClaudeMessages = 1,

    /// <summary>
    /// OpenAI Chat Completion 兼容接口（如 Ollama、DeepSeek 等）。
    /// </summary>
    OpenAICompatible = 2,

    /// <summary>
    /// Azure OpenAI 服务。
    /// </summary>
    AzureOpenAI = 3,
}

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
}