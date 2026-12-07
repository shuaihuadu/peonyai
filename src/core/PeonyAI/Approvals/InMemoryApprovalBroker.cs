// Copyright (c) ShuaiHua Du. All rights reserved.

using System.Collections.Concurrent;
using PeonyAI.Abstractions.Approvals;

namespace PeonyAI.Approvals;

/// <summary>
/// 基于内存等待队列实现的人机确认审批代理。
/// </summary>
public sealed class InMemoryApprovalBroker : IApprovalBroker
{
    private readonly ConcurrentDictionary<Guid, TaskCompletionSource<ApprovalDecision>> _pending = new();

    /// <inheritdoc />
    public async Task<ApprovalDecision> RequestApprovalAsync(
        ApprovalRequest request,
        CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(request);

        TaskCompletionSource<ApprovalDecision> completionSource = new(TaskCreationOptions.RunContinuationsAsynchronously);
        if (!this._pending.TryAdd(request.ApprovalId, completionSource))
        {
            throw new InvalidOperationException($"Duplicate approval request id: {request.ApprovalId}.");
        }

        await using CancellationTokenRegistration registration = cancellationToken.Register(() =>
        {
            if (this._pending.TryRemove(request.ApprovalId, out TaskCompletionSource<ApprovalDecision>? removed))
            {
                removed.TrySetCanceled(cancellationToken);
            }
        });

        try
        {
            return await completionSource.Task.ConfigureAwait(false);
        }
        finally
        {
            this._pending.TryRemove(request.ApprovalId, out _);
        }
    }

    /// <inheritdoc />
    public bool SubmitDecision(Guid approvalId, ApprovalDecision decision)
    {
        ArgumentNullException.ThrowIfNull(decision);
        if (!this._pending.TryRemove(approvalId, out TaskCompletionSource<ApprovalDecision>? completionSource))
        {
            return false;
        }

        return completionSource.TrySetResult(decision);
    }
}
