// Copyright (c) ShuaiHua Du. All rights reserved.

namespace PeonyAI.Agents;

/// <summary>
/// 表示执行外部智能体运行时安装或更新后的结果。
/// </summary>
/// <param name="Success">是否安装成功。</param>
/// <param name="AgentId">目标智能体标识。</param>
/// <param name="Message">面向用户的结果说明。</param>
/// <param name="Command">实际执行的安装命令摘要。</param>
/// <param name="Output">安装命令输出的尾部摘要。</param>
public sealed record AgentInstallResult(
    bool Success,
    string AgentId,
    string Message,
    string? Command = null,
    string? Output = null);
