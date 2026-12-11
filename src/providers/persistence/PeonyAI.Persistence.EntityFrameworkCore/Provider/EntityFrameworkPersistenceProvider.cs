// Copyright (c) ShuaiHua Du. All rights reserved.

namespace PeonyAI.Persistence.EntityFrameworkCore;

/// <inheritdoc />
public sealed class EntityFrameworkPersistenceProvider : IPersistenceProvider
{
    /// <inheritdoc />
    public async Task<TResult> ExecuteInTransactionAsync<TResult>(Func<Task<TResult>> operation, CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(operation);
        cancellationToken.ThrowIfCancellationRequested();

        TransactionOptions transactionOptions = new()
        {
            IsolationLevel = IsolationLevel.ReadCommitted,
            Timeout = TransactionManager.DefaultTimeout,
        };

        using TransactionScope scope = new(
            TransactionScopeOption.Required,
            transactionOptions,
            TransactionScopeAsyncFlowOption.Enabled);

        TResult result = await operation().ConfigureAwait(false);

        cancellationToken.ThrowIfCancellationRequested();
        scope.Complete();

        return result;
    }

    private static int GetSkipCount(int pageNumber, int pageSize)
    {
        return (pageNumber - 1) * pageSize;
    }
}
