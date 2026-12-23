// Copyright (c) ShuaiHua Du. All rights reserved.

namespace PeonyAI;

/// <summary>
/// 表示单轮智能体任务执行请求。
/// </summary>
/// <param name="TaskId">获取所属任务标识。</param>
/// <param name="FolderPath">获取已规范化的本机目标文件夹绝对路径。</param>
/// <param name="Prompt">获取用户输入内容。</param>
/// <param name="ExecutionMode">获取协作与权限模式。</param>
/// <param name="ModelProviderId">获取指定的模型提供方标识。</param>
/// <param name="ModelId">获取指定的模型名称。</param>
/// <param name="ProfileContext">获取当前本地用户信息摘要。</param>
/// <param name="ExternalSessionId">获取外部运行时的会话续跑标识。</param>
/// <param name="ContextFiles">获取用户引用的文件相对路径列表。</param>
/// <param name="EnvironmentVariables">获取可选的外部运行时进程环境变量覆盖项。</param>
public sealed record AgentRunRequest(
    Guid TaskId,
    string FolderPath,
    string Prompt,
    AgentExecutionMode ExecutionMode,
    string? ModelProviderId = null,
    string? ModelId = null,
    string? ProfileContext = null,
    string? ExternalSessionId = null,
    IReadOnlyList<string>? ContextFiles = null,
    IReadOnlyDictionary<string, string>? EnvironmentVariables = null)
{
    /// <summary>获取一个值，指示当前请求是否可交互确认 MCP 工具调用。</summary>
    public bool CanApproveMcpCalls { get; init; }

    /// <summary>
    /// 获取一个值，指示外部运行时的审批是否不得保存为持久授权。
    /// </summary>
    public bool RequiresSingleUseApprovals { get; init; }
}
