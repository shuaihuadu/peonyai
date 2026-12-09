// Copyright (c) ShuaiHua Du. All rights reserved.

using System.Globalization;

namespace PeonyAI;

/// <summary>
/// 提供跨平台 IANA / 系统时区解析、校验与本地时间上下文格式化工具。
/// </summary>
public static class TimeZoneResolver
{
    /// <summary>
    /// 获取当前操作系统的规范 IANA 时区标识（例如 <c>Asia/Shanghai</c>、<c>America/New_York</c>）。
    /// </summary>
    /// <returns>规范 IANA 时区标识；无法转换时返回系统时区 ID。</returns>
    public static string GetLocalIanaId()
    {
        return ToIanaId(TimeZoneInfo.Local);
    }

    /// <summary>
    /// 将给定 <see cref="TimeZoneInfo"/> 转换为规范 IANA 时区标识。
    /// </summary>
    /// <param name="timeZone">目标时区对象。</param>
    /// <returns>IANA 时区标识，或原始时区 ID。</returns>
    public static string ToIanaId(TimeZoneInfo timeZone)
    {
        ArgumentNullException.ThrowIfNull(timeZone);
        if (timeZone.HasIanaId)
        {
            return timeZone.Id;
        }

        return TimeZoneInfo.TryConvertWindowsIdToIanaId(timeZone.Id, out string? ianaId) && !string.IsNullOrWhiteSpace(ianaId)
            ? ianaId
            : timeZone.Id;
    }

    /// <summary>
    /// 校验给定的时区标识（支持 IANA 与 Windows ID）是否在当前运行环境中有效。
    /// </summary>
    /// <param name="timeZoneId">待校验的时区标识。</param>
    /// <returns>有效返回 <see langword="true"/>，否则返回 <see langword="false"/>。</returns>
    public static bool IsValidTimeZoneId(string? timeZoneId)
    {
        if (string.IsNullOrWhiteSpace(timeZoneId))
        {
            return false;
        }

        return TimeZoneInfo.TryFindSystemTimeZoneById(timeZoneId.Trim(), out _);
    }

    /// <summary>
    /// 按给定 IANA 或系统时区标识解析 <see cref="TimeZoneInfo"/>；为空或无效时回退至本机时区 <see cref="TimeZoneInfo.Local"/>。
    /// </summary>
    /// <param name="timeZoneId">可选的时区标识。</param>
    /// <returns>解析后的时区对象。</returns>
    public static TimeZoneInfo ResolveTimeZone(string? timeZoneId)
    {
        if (!string.IsNullOrWhiteSpace(timeZoneId)
            && TimeZoneInfo.TryFindSystemTimeZoneById(timeZoneId.Trim(), out TimeZoneInfo? resolved))
        {
            return resolved;
        }

        return TimeZoneInfo.Local;
    }

    /// <summary>
    /// 将指定 UTC 时刻转换为目标时区（默认本机时区）并格式化为包含 UTC 偏移量与 IANA 时区名的人类可读上下文文本。
    /// </summary>
    /// <param name="utcNow">当前 UTC 时间。</param>
    /// <param name="timeZone">可选目标时区；为空时使用本机时区。</param>
    /// <returns>形如 <c>2026-12-09 13:45:00 +08:00 (Asia/Shanghai)</c> 的时间上下文文本。</returns>
    public static string FormatLocalTimeContext(DateTimeOffset utcNow, TimeZoneInfo? timeZone = null)
    {
        TimeZoneInfo targetZone = timeZone ?? TimeZoneInfo.Local;
        DateTimeOffset local = TimeZoneInfo.ConvertTime(utcNow.ToUniversalTime(), targetZone);
        string ianaId = ToIanaId(targetZone);
        return $"{local.ToString("yyyy-MM-dd HH:mm:ss zzz", CultureInfo.InvariantCulture)} ({ianaId})";
    }
}
