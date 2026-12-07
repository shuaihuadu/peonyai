// Copyright (c) ShuaiHua Du. All rights reserved.

using Microsoft.Extensions.DependencyInjection;
using PeonyAI.Abstractions.Agents;

namespace PeonyAI.ClaudeCode;

/// <summary>
/// 提供将 Claude Code 适配器注册到依赖注入容器的扩展方法。
/// </summary>
public static class ClaudeCodeServiceCollectionExtensions
{
    /// <summary>
    /// 注册 <see cref="ClaudeCodeAgentAdapter"/> 作为智能体适配器。
    /// </summary>
    /// <param name="services">服务集合。</param>
    /// <returns>更新后的服务集合。</returns>
    public static IServiceCollection AddPeonyAIClaudeCode(this IServiceCollection services)
    {
        ArgumentNullException.ThrowIfNull(services);
        services.AddSingleton<IAgentAdapter, ClaudeCodeAgentAdapter>();
        return services;
    }
}
