// Copyright (c) ShuaiHua Du. All rights reserved.

namespace PeonyAI;

/// <summary>定时任务与执行历史仓储契约。</summary>
public interface IScheduleRepository
{
    /// <summary>列出所有定时任务计划。</summary>
    /// <param name="cancellationToken">取消令牌。</param>
    /// <returns>定时任务列表。</returns>
    Task<IReadOnlyList<ScheduleDefinition>> ListSchedulesAsync(CancellationToken cancellationToken = default);

    /// <summary>保存或更新一条定时任务计划。</summary>
    /// <param name="schedule">定时任务定义。</param>
    /// <param name="cancellationToken">取消令牌。</param>
    /// <returns>保存后的计划。</returns>
    Task<ScheduleDefinition> UpsertScheduleAsync(ScheduleDefinition schedule, CancellationToken cancellationToken = default);

    /// <summary>删除指定定时任务计划。</summary>
    /// <param name="id">定时任务标识。</param>
    /// <param name="cancellationToken">取消令牌。</param>
    /// <returns>是否删除了记录。</returns>
    Task<bool> DeleteScheduleAsync(string id, CancellationToken cancellationToken = default);

    /// <summary>写入一条定时任务执行历史并更新计划的最近运行摘要。</summary>
    /// <param name="run">执行记录。</param>
    /// <param name="lastRunSummary">计划最近执行摘要。</param>
    /// <param name="updatedAt">计划更新时间。</param>
    /// <param name="cancellationToken">取消令牌。</param>
    /// <returns>写入的执行记录。</returns>
    Task<ScheduleRunRecord> RecordScheduleRunAsync(ScheduleRunRecord run, string? lastRunSummary, DateTimeOffset updatedAt, CancellationToken cancellationToken = default);

    /// <summary>列出最近的定时任务执行记录。</summary>
    /// <param name="limit">最大返回条数。</param>
    /// <param name="cancellationToken">取消令牌。</param>
    /// <returns>按执行时间倒序排列的历史记录。</returns>
    Task<IReadOnlyList<ScheduleRunRecord>> ListScheduleRunsAsync(int limit = 50, CancellationToken cancellationToken = default);
}
