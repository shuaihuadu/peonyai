// Copyright (c) ShuaiHua Du. All rights reserved.

using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;

namespace PeonyAI;

/// <summary>保存宿主服务集合和应用配置，供 Peony AI 模块链式组装使用。</summary>
public sealed class PeonyAIBuilder
{
    /// <summary>获取 DI 服务集合。</summary>
    public IServiceCollection Services { get; }

    /// <summary>获取应用配置。</summary>
    public IConfiguration Configuration { get; }

    /// <summary>初始化 <see cref="PeonyAIBuilder"/> 实例。</summary>
    /// <param name="services">DI 服务集合。</param>
    /// <param name="configuration">应用配置。</param>
    internal PeonyAIBuilder(IServiceCollection services, IConfiguration configuration)
    {
        this.Services = services;
        this.Configuration = configuration;
    }
}
