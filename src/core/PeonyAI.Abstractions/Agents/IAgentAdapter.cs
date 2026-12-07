// Copyright (c) ShuaiHua Du. All rights reserved.

namespace PeonyAI.Abstractions.Agents;

/// <summary>
/// 定义内置与外部智能体运行时的统一适配契约。
/// </summary>
public interface IAgentAdapter
{
    /// <summary>
    /// 获取智能体运行时的静态描述信息。
    /// </summary>
    AgentDescriptor Descriptor { get; }

    /// <summary>
    /// 探测当前智能体运行时在本机的可用性。
    /// </summary>
    /// <param name="cancellationToken">取消令牌。</param>
    /// <returns>包含可用状态、版本和提示信息的探测结果。</returns>
    Task<AgentAvailability> CheckAvailabilityAsync(CancellationToken cancellationToken = default);

    /// <summary>
    /// 以统一流式事件执行一次智能体任务。
    /// </summary>
    /// <param name="request">任务执行请求。</param>
    /// <param name="cancellationToken">取消令牌。</param>
    /// <returns>异步流式事件序列。</returns>
    IAsyncEnumerable<AgentRunEvent> RunAsync(AgentRunRequest request, CancellationToken cancellationToken = default);
}
