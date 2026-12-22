// Copyright (c) ShuaiHua Du. All rights reserved.

namespace PeonyAI;

/// <summary>
/// 定义定时任务何时执行。
/// </summary>
/// <param name="Kind">触发方式。</param>
/// <param name="Time">日历规则必填的本地时间，精确到分钟；间隔规则留空。</param>
/// <param name="Date">仅一次性规则填写的本地日期。</param>
/// <param name="Weekdays">仅每周规则填写，至少选一个星期几，且不能重复。</param>
/// <param name="DayOfMonth">仅每月规则填写，取 1 至 31。</param>
/// <param name="StartAt">仅间隔规则填写的起算时刻，精确到分钟。</param>
/// <param name="IntervalMinutes">仅间隔规则填写的分钟数，必须大于 0。</param>
/// <remarks>保存计划时，与所选规则无关的字段必须留空。</remarks>
public sealed record ScheduleTrigger(
    ScheduleTriggerKind Kind,
    TimeOnly? Time = null,
    DateOnly? Date = null,
    DayOfWeek[]? Weekdays = null,
    int? DayOfMonth = null,
    DateTimeOffset? StartAt = null,
    int? IntervalMinutes = null);
