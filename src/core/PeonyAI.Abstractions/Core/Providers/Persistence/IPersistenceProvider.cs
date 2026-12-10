// Copyright (c) ShuaiHua Du. All rights reserved.

namespace PeonyAI;

/// <summary>定义业务持久化事务协调契约。</summary>
public interface IPersistenceProvider
{
    /// <summary>在单个数据库事务边界内执行异步操作。</summary>
    /// <typeparam name="TResult">操作返回值类型。</typeparam>
    /// <param name="operation">需要在事务内执行的异步委托。</param>
    /// <param name="cancellationToken">取消令牌。</param>
    /// <returns>操作返回值。</returns>
    Task<TResult> ExecuteInTransactionAsync<TResult>(Func<Task<TResult>> operation, CancellationToken cancellationToken = default);
}
