// Copyright (c) ShuaiHua Du. All rights reserved.

using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using Microsoft.EntityFrameworkCore.Storage.ValueConversion;
using Npgsql;

namespace PeonyAI;

/// <summary>提供 PostgreSQL 工作区连接与原生类型映射。</summary>
public sealed class PostgreSqlWorkspaceContext : WorkspaceDbContext
{
    private string ConnectionString { get; init; } = "Host=localhost;Database=peonyai_design";

    /// <summary>为配置的 PostgreSQL 数据库创建工作区仓储。</summary>
    public static EntityFrameworkWorkspaceStore CreateStore(string connectionString)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(connectionString);
        return new EntityFrameworkWorkspaceStore(() => new PostgreSqlWorkspaceContext { ConnectionString = connectionString }, "PostgreSql");
    }

    /// <inheritdoc />
    protected override void OnConfiguring(DbContextOptionsBuilder optionsBuilder) =>
        optionsBuilder.UseNpgsql(this.ConnectionString);

    /// <inheritdoc />
    protected override bool IsWriteConflict(Exception exception) => exception is PostgresException { SqlState: "40001" or "40P01" or "23505" };

    /// <inheritdoc />
    protected override void ConfigurePaths<TEntity>(EntityTypeBuilder<TEntity> entity)
    {
        entity.Property<byte[]>("PathHash").HasComputedColumnSql("sha256(convert_to(path, 'UTF8'))", stored: true);
        entity.HasIndex("PathHash").IsUnique();
    }

    /// <inheritdoc />
    protected override void OnModelCreating(ModelBuilder modelBuilder)
    {
        base.OnModelCreating(modelBuilder);
        modelBuilder.Entity<UserDefinedAgent>().Property(row => row.SkillIds).HasColumnType("jsonb");
        modelBuilder.Entity<TaskEventRecord>().Property(row => row.PayloadJson).HasColumnType("json");
        modelBuilder.Model.GetEntityTypes().Single(entity => entity.GetTableName() == "app_settings").FindProperty("Value")!.SetColumnType("json");
        ValueConverter<DateTimeOffset, DateTimeOffset> timestamp = new(value => value.ToUniversalTime(), value => value);
        foreach (IMutableProperty property in modelBuilder.Model.GetEntityTypes().SelectMany(entity => entity.GetProperties()))
        {
            if ((Nullable.GetUnderlyingType(property.ClrType) ?? property.ClrType) == typeof(DateTimeOffset))
            {
                property.SetValueConverter(timestamp);
            }
        }
    }
}
