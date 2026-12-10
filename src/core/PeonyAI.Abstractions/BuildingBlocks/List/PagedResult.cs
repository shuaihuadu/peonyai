// Copyright (c) ShuaiHua Du. All rights reserved.

namespace PeonyAI;

/// <summary>表示按页码分页的查询结果。</summary>
/// <typeparam name="T">单项数据类型。</typeparam>
public sealed class PagedResult<T>
{
    /// <summary>获取当前页的数据项集合。</summary>
    public IReadOnlyList<T> Items { get; }

    /// <summary>获取总记录数。</summary>
    public int TotalCount { get; }

    /// <summary>获取从 1 开始的当前页码。</summary>
    public int PageNumber { get; }

    /// <summary>获取每页记录数。</summary>
    public int PageSize { get; }

    /// <summary>获取总页数。</summary>
    public int TotalPages => this.TotalCount == 0 ? 0 : (int)Math.Ceiling(this.TotalCount / (double)this.PageSize);

    /// <summary>获取是否存在上一页。</summary>
    public bool HasPreviousPage => this.PageNumber > 1;

    /// <summary>获取是否存在下一页。</summary>
    public bool HasNextPage => this.PageNumber < this.TotalPages;

    /// <summary>初始化 <see cref="PagedResult{T}"/> 实例。</summary>
    /// <param name="items">当前页的数据项集合。</param>
    /// <param name="totalCount">总记录数。</param>
    /// <param name="pageNumber">从 1 开始的当前页码。</param>
    /// <param name="pageSize">每页记录数。</param>
    public PagedResult(IReadOnlyList<T> items, int totalCount, int pageNumber, int pageSize)
    {
        ArgumentNullException.ThrowIfNull(items);
        ArgumentOutOfRangeException.ThrowIfNegative(totalCount);
        ArgumentOutOfRangeException.ThrowIfLessThan(pageNumber, 1);
        ArgumentOutOfRangeException.ThrowIfLessThan(pageSize, 1);

        this.Items = items;
        this.TotalCount = totalCount;
        this.PageNumber = pageNumber;
        this.PageSize = pageSize;
    }
}
