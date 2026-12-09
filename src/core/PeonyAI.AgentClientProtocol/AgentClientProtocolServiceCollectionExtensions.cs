// Copyright (c) ShuaiHua Du. All rights reserved.

namespace PeonyAI.AgentClientProtocol;

/// <summary>
/// 提供将 Agent Client Protocol（ACP）通用适配器注册到依赖注入容器的扩展方法。
/// </summary>
public static class AgentClientProtocolServiceCollectionExtensions
{
    /// <summary>
    /// 注册一个通用 ACP 智能体运行时适配器实例。可按不同 <see cref="AcpAgentOptions"/> 多次调用以挂接多个本机 ACP 智能体。
    /// </summary>
    /// <param name="services">依赖注入服务集合。</param>
    /// <param name="options">可选的 ACP 启动配置；省略时使用默认 <c>acp</c> 标识并读取环境变量。</param>
    /// <returns>原服务集合，支持链式调用。</returns>
    public static IServiceCollection AddPeonyAIAgentClientProtocol(
        this IServiceCollection services,
        AcpAgentOptions? options = null)
    {
        ArgumentNullException.ThrowIfNull(services);
        AcpAgentOptions resolvedOptions = options ?? new AcpAgentOptions();
        services.AddSingleton<IAgentAdapter>(sp =>
            new AcpAgentAdapter(
                sp.GetRequiredService<IExternalProcessRunner>(),
                sp.GetRequiredService<IStdioJsonRpcClientFactory>(),
                sp.GetRequiredService<IApprovalPolicy>(),
                sp.GetRequiredService<IWorkspaceFileGuard>(),
                resolvedOptions));
        return services;
    }
}
