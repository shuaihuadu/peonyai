// Copyright (c) ShuaiHua Du. All rights reserved.

namespace PeonyAI;

/// <summary>
/// 解析并匹配用户友好的定时任务频率表达（如“每天 09:00”“每个工作日 09:30”“每周五 17:30”“每月 1 日 10:00”）。
/// </summary>
public static partial class ScheduleCadenceMatcher
{
    /// <summary>
    /// 判断指定频率表达在给定本地时间点（精确到分钟）是否应触发。
    /// </summary>
    /// <param name="cadence">定时频率文本。</param>
    /// <param name="localTime">当前本地时间。</param>
    /// <returns>到期需要触发时返回 <see langword="true"/>。</returns>
    public static bool IsDueAt(string cadence, DateTimeOffset localTime)
    {
        if (string.IsNullOrWhiteSpace(cadence))
        {
            return false;
        }

        Match timeMatch = TimePattern().Match(cadence);
        if (!timeMatch.Success)
        {
            return false;
        }

        int targetHour = int.Parse(timeMatch.Groups[1].Value, CultureInfo.InvariantCulture);
        int targetMinute = int.Parse(timeMatch.Groups[2].Value, CultureInfo.InvariantCulture);
        if (localTime.Hour != targetHour || localTime.Minute != targetMinute)
        {
            return false;
        }

        string trimmed = cadence.Trim();
        if (trimmed.StartsWith("每天", StringComparison.Ordinal) || trimmed.StartsWith("Daily", StringComparison.OrdinalIgnoreCase))
        {
            return true;
        }

        if (trimmed.StartsWith("每个工作日", StringComparison.Ordinal) || trimmed.StartsWith("Weekdays", StringComparison.OrdinalIgnoreCase))
        {
            return localTime.DayOfWeek is >= DayOfWeek.Monday and <= DayOfWeek.Friday;
        }

        if (trimmed.StartsWith("每周", StringComparison.Ordinal))
        {
            DayOfWeek? expected = trimmed.Length >= 3 ? ParseChineseDayOfWeek(trimmed[2]) : null;
            return expected is not null && localTime.DayOfWeek == expected.Value;
        }

        Match englishWeeklyMatch = EnglishWeeklyPattern().Match(trimmed);
        if (englishWeeklyMatch.Success)
        {
            DayOfWeek? expected = ParseEnglishDayOfWeek(englishWeeklyMatch.Groups[1].Value);
            return expected is not null && localTime.DayOfWeek == expected.Value;
        }

        Match monthlyMatch = MonthlyDayPattern().Match(trimmed);
        if (monthlyMatch.Success)
        {
            int targetDay = int.Parse(monthlyMatch.Groups[1].Value, CultureInfo.InvariantCulture);
            return localTime.Day == targetDay;
        }

        Match englishMonthlyMatch = EnglishMonthlyPattern().Match(trimmed);
        if (englishMonthlyMatch.Success)
        {
            int targetDay = int.Parse(englishMonthlyMatch.Groups[1].Value, CultureInfo.InvariantCulture);
            return localTime.Day == targetDay;
        }

        return false;
    }

    private static DayOfWeek? ParseChineseDayOfWeek(char dayChar)
    {
        return dayChar switch
        {
            '一' => DayOfWeek.Monday,
            '二' => DayOfWeek.Tuesday,
            '三' => DayOfWeek.Wednesday,
            '四' => DayOfWeek.Thursday,
            '五' => DayOfWeek.Friday,
            '六' => DayOfWeek.Saturday,
            '日' or '天' => DayOfWeek.Sunday,
            _ => null,
        };
    }

    private static DayOfWeek? ParseEnglishDayOfWeek(string token)
    {
        return token.Trim().ToLowerInvariant() switch
        {
            "mon" or "monday" => DayOfWeek.Monday,
            "tue" or "tues" or "tuesday" => DayOfWeek.Tuesday,
            "wed" or "wednesday" => DayOfWeek.Wednesday,
            "thu" or "thur" or "thurs" or "thursday" => DayOfWeek.Thursday,
            "fri" or "friday" => DayOfWeek.Friday,
            "sat" or "saturday" => DayOfWeek.Saturday,
            "sun" or "sunday" => DayOfWeek.Sunday,
            _ => null,
        };
    }

    [GeneratedRegex(@"(\d{1,2}):(\d{2})")]
    private static partial Regex TimePattern();

    [GeneratedRegex(@"每月\s*(\d{1,2})\s*日")]
    private static partial Regex MonthlyDayPattern();

    [GeneratedRegex(@"^Weekly\s+(Mon(?:day)?|Tue(?:s|sday)?|Wed(?:nesday)?|Thu(?:r|rs|rsday)?|Fri(?:day)?|Sat(?:urday)?|Sun(?:day)?)\b", RegexOptions.IgnoreCase | RegexOptions.CultureInvariant)]
    private static partial Regex EnglishWeeklyPattern();

    [GeneratedRegex(@"^Monthly\s+(\d{1,2})(?:st|nd|rd|th)?\b", RegexOptions.IgnoreCase | RegexOptions.CultureInvariant)]
    private static partial Regex EnglishMonthlyPattern();
}
