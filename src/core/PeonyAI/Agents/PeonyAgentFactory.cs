// Copyright (c) ShuaiHua Du. All rights reserved.

namespace PeonyAI;

/// <summary>根据业务层选定的定义创建独立的 Peony 执行实例。</summary>
/// <param name="store">模型提供方仓储。</param>
/// <param name="chatClientFactory">模型客户端工厂。</param>
/// <param name="fileGuard">文件夹边界保护服务。</param>
/// <param name="approvalBroker">审批代理。</param>
/// <param name="skillScanner">技能扫描器。</param>
/// <param name="timeProvider">可选时钟提供器。</param>
/// <param name="mcpTools">MCP 工具装配服务。</param>
public sealed class PeonyAgentFactory(
    IModelProviderRepository store,
    ChatClientFactory chatClientFactory,
    IWorkspaceFileGuard fileGuard,
    IApprovalBroker approvalBroker,
    SkillDirectoryScanner skillScanner,
    TimeProvider? timeProvider = null,
    PeonyMcpTools? mcpTools = null)
{
    /// <summary>创建使用指定自定义配置的执行实例。</summary>
    /// <param name="definition">业务层选定的智能体定义。</param>
    /// <returns>配置独立的执行实例。</returns>
    public IAgentAdapter Create(UserDefinedAgent definition)
    {
        ArgumentNullException.ThrowIfNull(definition);
        return new PeonyAgentAdapter(
            store, chatClientFactory, fileGuard, approvalBroker, skillScanner,
            timeProvider, definition.Name, definition.Instructions, definition.SkillIds, mcpTools);
    }

}
