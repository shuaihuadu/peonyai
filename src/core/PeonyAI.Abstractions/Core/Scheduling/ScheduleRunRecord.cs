// Copyright (c) ShuaiHua Du. All rights reserved.

namespace PeonyAI;

/// <summary>
/// 记录一次定时任务的执行历史。
/// </summary>
/// <param name="Id">获取执行记录标识。</param>
/// <param name="ScheduleId">获取所属定时任务标识。</param>
/// <param name="Status">获取执行状态。</param>
/// <param name="Summary">获取产出与结果摘要。</param>
/// <param name="ExecutedAt">获取执行时间。</param>
/// <param name="TaskId">获取关联任务标识；执行未创建任务时为空。</param>
public sealed record ScheduleRunRecord(
    string Id,
    string ScheduleId,
    string Status,
    string Summary,
    DateTimeOffset ExecutedAt,
    Guid? TaskId = null);
