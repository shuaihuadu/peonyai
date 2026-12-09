// Copyright (c) ShuaiHua Du. All rights reserved.

using System.Globalization;
using Microsoft.Data.Sqlite;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata;
using Microsoft.EntityFrameworkCore.Storage.ValueConversion;

namespace PeonyAI;

/// <summary>提供 SQLite 文件数据库连接与历史工作区的类型映射。</summary>
public sealed class SqliteWorkspaceContext : WorkspaceDbContext
{
    private string ConnectionString { get; init; } = "Data Source=:memory:";

    /// <summary>为本机数据库文件创建使用共享 CRUD 的仓储。</summary>
    public static EntityFrameworkWorkspaceStore CreateStore(string path)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(path);
        string fullPath = Path.GetFullPath(path);
        string connectionString = new SqliteConnectionStringBuilder { DataSource = fullPath, ForeignKeys = true }.ToString();
        return new EntityFrameworkWorkspaceStore(() => new SqliteWorkspaceContext { ConnectionString = connectionString }, fullPath);
    }

    /// <inheritdoc />
    protected override void OnConfiguring(DbContextOptionsBuilder optionsBuilder) =>
        optionsBuilder.UseSqlite(this.ConnectionString);

    /// <inheritdoc />
    protected override bool IsWriteConflict(Exception exception) => exception is SqliteException { SqliteErrorCode: 5 or 6 };

    /// <inheritdoc />
    protected override void OnModelCreating(ModelBuilder modelBuilder)
    {
        base.OnModelCreating(modelBuilder);
        ValueConverter<DateTimeOffset, string> timestamp = new(value => value.ToUniversalTime().ToString("O", CultureInfo.InvariantCulture), value => DateTimeOffset.Parse(value, CultureInfo.InvariantCulture));
        foreach (IMutableProperty property in modelBuilder.Model.GetEntityTypes().SelectMany(entity => entity.GetProperties()))
        {
            Type type = Nullable.GetUnderlyingType(property.ClrType) ?? property.ClrType;
            if (type == typeof(Guid))
            {
                property.SetProviderClrType(typeof(string));
            }
            else if (type == typeof(DateTimeOffset))
            {
                property.SetValueConverter(timestamp);
            }
        }
    }
}
