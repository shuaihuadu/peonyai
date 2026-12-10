// Copyright (c) ShuaiHua Du. All rights reserved.

namespace PeonyAI.EntityFrameworkCore;

/// <summary>描述数据库迁移执行前后的状态。</summary>
public sealed class DatabaseMigrationResult
{
    /// <summary>获取数据库是否在本次迁移中创建。</summary>
    public bool DatabaseCreated { get; init; }

    /// <summary>获取执行前是否没有待应用的迁移。</summary>
    public bool IsUpToDate { get; init; }

    /// <summary>获取本次执行后新增的迁移标识。</summary>
    public IReadOnlyList<string> AppliedMigrations { get; init; } = [];

    /// <summary>获取执行后数据库中已应用的迁移总数。</summary>
    public int TotalAppliedInDatabase { get; init; }
}
