// Copyright (c) ShuaiHua Du. All rights reserved.

using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;

namespace PeonyAI;

/// <summary>提供创建 Peony AI 服务构建器的扩展方法。</summary>
public static class ServiceCollectionExtensions
{
    /// <summary>为指定服务集合和应用配置创建 Peony AI 服务构建器。</summary>
    /// <param name="services">DI 服务集合。</param>
    /// <param name="configuration">宿主应用配置。</param>
    /// <returns>用于链式组装基础设施的 <see cref="PeonyAIBuilder"/>。</returns>
    public static PeonyAIBuilder AddPeonyAI(this IServiceCollection services, IConfiguration configuration)
    {
        ArgumentNullException.ThrowIfNull(services);
        ArgumentNullException.ThrowIfNull(configuration);

        return new PeonyAIBuilder(services, configuration);
    }
}
