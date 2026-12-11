// Copyright (c) ShuaiHua Du. All rights reserved.

namespace PeonyAI.Persistence.EntityFrameworkCore;

/// <summary>保存 MCP 服务配置，更新配置时保留首次创建时间。</summary>
/// <param name="dbContextFactory">创建独立数据库上下文的工厂。</param>
internal sealed class McpServerRepository(IPeonyAIDbContextFactory dbContextFactory) : IMcpServerRepository
{
    /// <inheritdoc />
    public async Task<IReadOnlyList<McpServerDefinition>> ListMcpServersAsync(CancellationToken cancellationToken = default)
    {
        await using PeonyAIDbContext context = dbContextFactory.Build();
        List<McpServerEntity> entities = await context.Set<McpServerEntity>().AsNoTracking()
            .OrderByDescending(row => row.CreatedAt).ToListAsync(cancellationToken).ConfigureAwait(false);
        return entities.Select(ToModel).ToArray();
    }

    /// <inheritdoc />
    public async Task<McpServerDefinition> UpsertMcpServerAsync(McpServerDefinition server, CancellationToken cancellationToken = default)
    {
        await using PeonyAIDbContext context = dbContextFactory.Build();
        McpServerEntity? existing = await context.Set<McpServerEntity>().AsTracking().SingleOrDefaultAsync(row => row.Id == server.Id, cancellationToken).ConfigureAwait(false);
        McpServerEntity entity = new()
        {
            Id = server.Id, Name = server.Name, TransportType = server.TransportType, Endpoint = server.Endpoint,
            Enabled = server.Enabled, CreatedAt = existing?.CreatedAt ?? server.CreatedAt,
        };
        if (existing is null)
        {
            context.Add(entity);
        }
        else
        {
            context.Entry(existing).CurrentValues.SetValues(entity);
        }

        await context.SaveChangesAsync(cancellationToken).ConfigureAwait(false);
        return ToModel(entity);
    }

    /// <inheritdoc />
    public async Task<bool> DeleteMcpServerAsync(string id, CancellationToken cancellationToken = default)
    {
        await using PeonyAIDbContext context = dbContextFactory.Build();
        return await context.Set<McpServerEntity>().Where(row => row.Id == id).ExecuteDeleteAsync(cancellationToken).ConfigureAwait(false) > 0;
    }

    private static McpServerDefinition ToModel(McpServerEntity entity) => new(entity.Id, entity.Name, entity.TransportType, entity.Endpoint, entity.Enabled, entity.CreatedAt);
}
