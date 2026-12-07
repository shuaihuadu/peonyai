// Copyright (c) ShuaiHua Du. All rights reserved.

namespace PeonyAI.AgentClientProtocol;

/// <summary>
/// 表示单个 Agent Client Protocol（ACP）本机智能体运行时的启动配置。
/// </summary>
/// <param name="Id">智能体唯一标识（默认 <c>acp</c>）。</param>
/// <param name="Name">显示名称。</param>
/// <param name="Description">简要说明。</param>
/// <param name="AccentColor">主题强调色。</param>
/// <param name="Command">ACP 服务端可执行命令名或绝对路径；留空时读取环境变量 <c>PEONYAI_ACP_COMMAND</c>。</param>
/// <param name="Arguments">传递给 ACP 服务端的命令行参数；留空时读取环境变量 <c>PEONYAI_ACP_ARGS</c>。</param>
/// <param name="EnvironmentVariables">可选的附加环境变量。</param>
public sealed record AcpAgentOptions(
    string Id = "acp",
    string Name = "ACP Agent",
    string Description = "Agent Client Protocol (ACP) 通用本机运行时",
    string AccentColor = "#0f766e",
    string? Command = null,
    IReadOnlyList<string>? Arguments = null,
    IReadOnlyDictionary<string, string>? EnvironmentVariables = null)
{
    /// <summary>
    /// 默认的环境变量名，用于指定本机 ACP 可执行命令。
    /// </summary>
    public const string CommandEnvironmentVariable = "PEONYAI_ACP_COMMAND";

    /// <summary>
    /// 默认的环境变量名，用于指定本机 ACP 启动参数（空格分隔）。
    /// </summary>
    public const string ArgumentsEnvironmentVariable = "PEONYAI_ACP_ARGS";
}
