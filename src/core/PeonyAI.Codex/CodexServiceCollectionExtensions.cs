// Copyright (c) ShuaiHua Du. All rights reserved.

using Microsoft.Extensions.DependencyInjection;
using PeonyAI.Abstractions.Agents;

namespace PeonyAI.Codex;

/// <summary>
/// 提供将 Codex 适配器注册到依赖注入容器的扩展方法。
/// </summary>
public static class CodexServiceCollectionExtensions
{
    /// <summary>
    /// 注册 <see cref="CodexAgentAdapter"/> 作为智能体适配器。
    /// </summary>
    /// <param name="services">服务集合。</param>
    /// <returns>更新后的服务集合。</returns>
    public static IServiceCollection AddPeonyAICodex(this IServiceCollection services)
    {
        ArgumentNullException.ThrowIfNull(services);
        services.AddSingleton<IAgentAdapter, CodexAgentAdapter>();
        return services;
    }
}
