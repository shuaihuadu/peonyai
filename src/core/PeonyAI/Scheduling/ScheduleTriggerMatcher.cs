// Copyright (c) ShuaiHua Du. All rights reserved.

namespace PeonyAI;

/// <summary>匹配当前调度分钟的时间触发器。</summary>
public static class ScheduleTriggerMatcher
{
    /// <summary>判断触发器是否在当前分钟到期，排除调度器启动之前的时刻。</summary>
    /// <param name="trigger">已校验的时间触发器。</param>
    /// <param name="zone">日历规则使用的时区。</param>
    /// <param name="now">本次检查时间。</param>
    /// <param name="runningSince">调度器启动时间。</param>
    /// <returns>当前分钟应触发时为 <see langword="true"/>。</returns>
    public static bool IsDueAt(ScheduleTrigger trigger, TimeZoneInfo zone, DateTimeOffset now, DateTimeOffset runningSince)
    {
        long utcTicks = now.UtcTicks;
        DateTimeOffset minute = new(utcTicks - (utcTicks % TimeSpan.TicksPerMinute), TimeSpan.Zero);
        if (minute < runningSince)
        {
            return false;
        }

        if (trigger.Kind == ScheduleTriggerKind.Interval)
        {
            return trigger.StartAt is DateTimeOffset start && trigger.IntervalMinutes is > 0
                && minute >= start && (minute - start).Ticks % (trigger.IntervalMinutes.Value * TimeSpan.TicksPerMinute) == 0;
        }

        DateTimeOffset local = TimeZoneInfo.ConvertTime(minute, zone);
        DateTime localWallTime = local.DateTime;
        if (trigger.Time != TimeOnly.FromDateTime(localWallTime)
            || (zone.IsAmbiguousTime(localWallTime) && local.Offset != zone.GetAmbiguousTimeOffsets(localWallTime).Max()))
        {
            return false;
        }

        return trigger.Kind switch
        {
            ScheduleTriggerKind.Once => trigger.Date == DateOnly.FromDateTime(localWallTime),
            ScheduleTriggerKind.Daily => true,
            ScheduleTriggerKind.Weekly => trigger.Weekdays?.Contains(local.DayOfWeek) == true,
            ScheduleTriggerKind.Monthly => trigger.DayOfMonth == local.Day,
            _ => false,
        };
    }
}
