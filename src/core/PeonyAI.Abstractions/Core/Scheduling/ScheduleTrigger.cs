// Copyright (c) ShuaiHua Du. All rights reserved.

namespace PeonyAI;

/// <summary>定义定时任务何时执行。</summary>
/// <param name="Kind">触发方式。</param>
/// <param name="Time">日历规则的本地执行时间。</param>
/// <param name="Date">一次性规则的本地执行日期。</param>
/// <param name="Weekdays">每周规则选中的星期。</param>
/// <param name="DayOfMonth">每月规则的执行日期。</param>
/// <param name="StartAt">间隔规则的起算时刻。</param>
/// <param name="IntervalMinutes">间隔规则的分钟数。</param>
public sealed record ScheduleTrigger(
    ScheduleTriggerKind Kind,
    TimeOnly? Time = null,
    DateOnly? Date = null,
    DayOfWeek[]? Weekdays = null,
    int? DayOfMonth = null,
    DateTimeOffset? StartAt = null,
    int? IntervalMinutes = null);
