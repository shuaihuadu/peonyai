// Copyright (c) ShuaiHua Du. All rights reserved.

namespace PeonyAI.Abstractions.Extensions;

/// <summary>
/// 表示 MCP 服务连通性测试与工具探测的结果。
/// </summary>
/// <param name="Success">获取连接与握手是否成功。</param>
/// <param name="Message">获取结果说明或错误信息。</param>
/// <param name="ToolNames">获取探测到的可用工具名称列表。</param>
public sealed record McpTestResult(
    bool Success,
    string Message,
    IReadOnlyList<string> ToolNames);
