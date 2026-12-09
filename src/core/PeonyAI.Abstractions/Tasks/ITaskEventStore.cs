// Copyright (c) ShuaiHua Du. All rights reserved.

namespace PeonyAI;

/// <summary>任务事件流持久化契约。</summary>
public interface ITaskEventStore
{
    /// <summary>向任务追加一条流式事件记录并返回自增序号。</summary>
    /// <param name="taskId">任务标识。</param>
    /// <param name="eventType">事件类型。</param>
    /// <param name="payloadJson">事件载荷 JSON。</param>
    /// <param name="cancellationToken">取消令牌。</param>
    /// <returns>持久化的事件记录。</returns>
    Task<TaskEventRecord> AppendTaskEventAsync(Guid taskId, string eventType, string payloadJson, CancellationToken cancellationToken = default);

    /// <summary>读取指定任务在给定序号之后的事件列表。</summary>
    /// <param name="taskId">任务标识。</param>
    /// <param name="afterSeq">起始序号（不含）。</param>
    /// <param name="cancellationToken">取消令牌。</param>
    /// <returns>按序号升序排列的事件列表。</returns>
    Task<IReadOnlyList<TaskEventRecord>> ListTaskEventsAsync(Guid taskId, long afterSeq = 0, CancellationToken cancellationToken = default);
}
