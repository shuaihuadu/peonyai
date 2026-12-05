// Copyright (c) ShuaiHua Du. All rights reserved.

namespace PeonyAI;

/// <summary>
/// 公开 <c>AddPeonyAI()</c> 静态扩展方法，唯一用户入口。
/// </summary>
public static class PeonyAIServiceCollectionExtensions
{
    /// <summary>
    /// 注册 PeonyAI 服务并创建 Builder。
    /// </summary>
    /// <param name="services">服务集合。</param>
    /// <param name="configuration">应用配置。</param>
    /// <param name="sectionName">根配置节名称。</param>
    /// <returns>用于继续装配 Provider 的 Builder。</returns>
    public static IPeonyAIBuilder AddPeonyAI(this IServiceCollection services, IConfiguration configuration, string sectionName = "PeonyAI")
    {
        ArgumentNullException.ThrowIfNull(services);
        ArgumentNullException.ThrowIfNull(configuration);

        services.TryAddSingleton(configuration);

        services.AddOptions<PeonyAIOptions>()
            .Bind(configuration.GetSection(sectionName))
            .ValidateOnStart();

        return new PeonyAIBuilder(services, configuration);
    }
}
