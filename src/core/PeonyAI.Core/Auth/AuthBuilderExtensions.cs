// Copyright (c) ShuaiHua Du. All rights reserved.

namespace PeonyAI;

/// <summary><see cref="IAuthService"/> 的 DI 注册入口。</summary>
public static class AuthBuilderExtensions
{
    /// <summary>
    /// 注册默认身份验证服务。
    /// </summary>
    /// <param name="builder">PeonyAI 构建器。</param>
    /// <returns>当前 PeonyAI 构建器。</returns>
    public static IPeonyAIBuilder UseDefaultAuthService(this IPeonyAIBuilder builder)
    {
        ArgumentNullException.ThrowIfNull(builder);

        builder.Services.AddScoped<IAuthService, AuthService>();
        builder.Services.TryAddSingleton(TimeProvider.System);
        builder.Services.TryAddEnumerable(ServiceDescriptor.Singleton<IValidateOptions<AuthOptions>, AuthOptionsValidator>());
        builder.Services.AddOptions<AuthOptions>().Bind(builder.Configuration.GetSection("PeonyAI:Auth"));

        return builder;
    }
}
