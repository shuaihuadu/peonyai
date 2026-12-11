// Copyright (c) ShuaiHua Du. All rights reserved.

namespace PeonyAI.Persistence.EntityFrameworkCore;

/// <summary>配置 MCP 服务的传输类型存储转换。</summary>
internal sealed class McpServerConfiguration : IEntityTypeConfiguration<McpServerEntity>
{
    /// <inheritdoc />
    public void Configure(EntityTypeBuilder<McpServerEntity> builder)
    {
        builder.Property(row => row.TransportType).HasConversion<string>();
    }
}
