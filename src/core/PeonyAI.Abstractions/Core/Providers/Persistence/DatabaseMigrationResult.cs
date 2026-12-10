// Copyright (c) ShuaiHua Du. All rights reserved.

namespace PeonyAI;

/// <summary>表示一次数据库架构迁移的执行结果。</summary>
public sealed record DatabaseMigrationResult
{
    /// <summary>获取本次是否新建了数据库。</summary>
    public bool DatabaseCreated { get; init; }

    /// <summary>获取执行前数据库是否已处于最新迁移版本。</summary>
    public bool IsUpToDate { get; init; }

    /// <summary>获取本次新应用的迁移名称列表。</summary>
    public IReadOnlyList<string> AppliedMigrations { get; init; } = [];

    /// <summary>获取数据库中累计已应用的迁移数量。</summary>
    public int TotalAppliedInDatabase { get; init; }
}
