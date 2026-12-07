// Copyright (c) ShuaiHua Du. All rights reserved.

namespace PeonyAI.Abstractions.Agents;

/// <summary>
/// 描述智能体运行时的能力标记。
/// </summary>
/// <param name="SupportsStreaming">获取是否支持流式输出。</param>
/// <param name="SupportsApproval">获取是否支持交互式操作确认。</param>
/// <param name="SupportsSessionResume">获取是否支持多轮会话续跑。</param>
/// <param name="SupportsCustomInstructions">获取是否支持自定义指令配置。</param>
public sealed record AgentCapabilities(
    bool SupportsStreaming,
    bool SupportsApproval,
    bool SupportsSessionResume,
    bool SupportsCustomInstructions);
