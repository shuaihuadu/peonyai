// Copyright (c) ShuaiHua Du. All rights reserved.

namespace PeonyAI.Abstractions.Models;

/// <summary>
/// 表示模型提供方使用的协议类型。
/// </summary>
public enum ModelProviderKind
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
    /// OpenAI Chat Completion 兼容接口（如 Azure OpenAI、Ollama、DeepSeek 等）。
    /// </summary>
    OpenAICompatible = 2,
}
