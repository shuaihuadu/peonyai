// Copyright (c) ShuaiHua Du. All rights reserved.

namespace PeonyAI.Abstractions.Extensions;

/// <summary>
/// 表示 MCP 服务的传输接入方式。
/// </summary>
public enum McpTransportType
{
    /// <summary>
    /// 本地子进程标准输入输出（Stdio）。
    /// </summary>
    Stdio = 0,

    /// <summary>
    /// 远程地址（Streamable HTTP / SSE）。
    /// </summary>
    Http = 1,
}
