// Copyright (c) ShuaiHua Du. All rights reserved.

namespace PeonyAI.Abstractions.Extensions;

/// <summary>
/// 表示已配置的 MCP 服务定义。
/// </summary>
/// <param name="Id">获取服务唯一标识。</param>
/// <param name="Name">获取展示名称。</param>
/// <param name="TransportType">获取传输类型。</param>
/// <param name="Endpoint">获取启动命令或远程服务地址。</param>
/// <param name="Enabled">获取是否启用该服务。</param>
/// <param name="CreatedAt">获取创建时间。</param>
public sealed record McpServerDefinition(
    string Id,
    string Name,
    McpTransportType TransportType,
    string Endpoint,
    bool Enabled,
    DateTimeOffset CreatedAt);
