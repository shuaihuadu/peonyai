// Copyright (c) ShuaiHua Du. All rights reserved.

namespace PeonyAI;

/// <summary>
/// 注册默认 Agent 运行时服务。
/// </summary>
public static class AgentRuntimeBuilderExtensions
{
    /// <summary>
    /// 注册使用当前 LLM Provider 的默认 Agent 运行时。
    /// </summary>
    /// <param name="builder">PeonyAI 构建器。</param>
    /// <returns>当前 PeonyAI 构建器。</returns>
    public static IPeonyAIBuilder UseDefaultAgentRuntime(this IPeonyAIBuilder builder)
    {
        ArgumentNullException.ThrowIfNull(builder);

        builder.Services.TryAddScoped<IAgentBuildOptionsResolver, AgentBuildOptionsResolver>();
        builder.Services.TryAddScoped<IAgentFactory, AgentFactory>();
        builder.Services.TryAddScoped<IAgentBuildService, AgentBuildService>();

        return builder;
    }
}