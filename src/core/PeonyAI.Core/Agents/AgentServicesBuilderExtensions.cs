// Copyright (c) ShuaiHua Du. All rights reserved.

namespace PeonyAI;

/// <summary>
/// 提供 Agent 管理与版本服务注册入口。
/// </summary>
public static class AgentServicesBuilderExtensions
{
    /// <summary>
    /// 注册默认 Agent 管理和版本服务。
    /// </summary>
    /// <param name="builder">PeonyAI Builder DSL 入口。</param>
    /// <returns>供链式调用的 <paramref name="builder"/>。</returns>
    public static IPeonyAIBuilder UseDefaultAgentServices(this IPeonyAIBuilder builder)
    {
        ArgumentNullException.ThrowIfNull(builder);

        builder.Services.TryAddScoped<IAgentService, AgentService>();
        builder.Services.TryAddScoped<IAgentVersionService, AgentVersionService>();

        return builder;
    }
}