// Copyright (c) ShuaiHua Du. All rights reserved.

namespace PeonyAI;

/// <summary>定时任务的时间触发方式。</summary>
public enum ScheduleTriggerKind
{
    /// <summary>仅在指定日期和时间执行一次。</summary>
    Once = 1,

    /// <summary>每天执行。</summary>
    Daily,

    /// <summary>每周在指定的星期执行。</summary>
    Weekly,

    /// <summary>每月在指定日期执行。</summary>
    Monthly,

    /// <summary>从指定时刻起按固定间隔执行。</summary>
    Interval,
}
