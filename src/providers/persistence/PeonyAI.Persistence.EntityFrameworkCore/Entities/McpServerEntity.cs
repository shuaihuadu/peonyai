// Copyright (c) ShuaiHua Du. All rights reserved.

namespace PeonyAI.Persistence.EntityFrameworkCore;

/// <summary>表示 MCP 服务的连接配置与启用状态。</summary>
[Comment("MCP 服务配置")]
internal sealed class McpServerEntity
{
    /// <summary>获取或设置 MCP 服务的唯一标识。</summary>
    [Key, Required, Comment("服务标识")]
    public required string Id { get; set; }

    /// <summary>获取或设置服务的展示名称。</summary>
    [Required, Comment("展示名称")]
    public required string Name { get; set; }

    /// <summary>获取或设置连接服务时使用的传输类型。</summary>
    [Comment("传输类型")]
    public McpTransportType TransportType { get; set; }

    /// <summary>获取或设置启动命令或远程服务地址，其含义由传输类型决定。</summary>
    [Required, Comment("命令或服务地址")]
    public required string Endpoint { get; set; }

    /// <summary>获取或设置服务是否启用。</summary>
    [Comment("是否启用")]
    public bool Enabled { get; set; }

    /// <summary>获取或设置首次保存服务配置的时间，更新配置时保留原值。</summary>
    [Comment("创建时间")]
    public DateTimeOffset CreatedAt { get; set; }
}
