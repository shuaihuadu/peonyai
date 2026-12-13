// Copyright (c) ShuaiHua Du. All rights reserved.

namespace PeonyAI;

/// <summary>
/// 表示模型提供方使用的协议类型。
/// </summary>
public enum ModelApiFormat
{
    /// <summary>
    /// 使用 OpenAI Chat Completions 协议。
    /// </summary>
    OpenAIChatCompletions = 0,
    /// <summary>
    /// 使用 OpenAI Responses 协议。
    /// </summary>
    OpenAIResponses = 1,
    /// <summary>
    /// 使用 Anthropic Messages 协议。
    /// </summary>
    AnthropicMessages = 2,
    /// <summary>
    /// 使用 Gemini GenerateContent 协议。
    /// </summary>
    GeminiGenerateContent = 3
}
