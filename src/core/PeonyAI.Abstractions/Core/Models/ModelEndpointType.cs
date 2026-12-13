// Copyright (c) ShuaiHua Du. All rights reserved.

namespace PeonyAI;

/// <summary>
/// 表示模型服务的端点规则，不代表模型或通信协议。
/// </summary>
public enum ModelEndpointType
{
    /// <summary>使用自定义协议端点。</summary>
    Custom = 0,
    /// <summary>使用 OpenAI 官方端点规则。</summary>
    OpenAI = 1,
    /// <summary>使用 Anthropic 官方端点规则。</summary>
    Anthropic = 2,
    /// <summary>使用 Google Gemini 端点规则。</summary>
    Google = 3,
    /// <summary>使用 Azure AI 端点规则。</summary>
    Azure = 4,
}
