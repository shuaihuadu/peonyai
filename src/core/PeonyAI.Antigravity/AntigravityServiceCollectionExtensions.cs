// Copyright (c) ShuaiHua Du. All rights reserved.

using Microsoft.Extensions.DependencyInjection;
using PeonyAI.Abstractions.Agents;

namespace PeonyAI.Antigravity;

/// <summary>
/// 提供将 Google Antigravity 适配器注册到依赖注入容器的扩展方法。
/// </summary>
public static class AntigravityServiceCollectionExtensions
{
    /// <summary>
    /// 注册 <see cref="AntigravityAgentAdapter"/> 作为智能体适配器。
    /// </summary>
    /// <param name="services">服务集合。</param>
    /// <returns>更新后的服务集合。</returns>
    public static IServiceCollection AddPeonyAIAntigravity(this IServiceCollection services)
    {
        ArgumentNullException.ThrowIfNull(services);
        services.AddSingleton<IAgentAdapter, AntigravityAgentAdapter>();
        return services;
    }
}
