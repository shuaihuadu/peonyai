import type { AppLocale } from "../i18n/resources";

export interface TimeZoneOption {
    id: string;
    label: string;
}

const PRESET_TIME_ZONES: readonly string[] = [
    "Asia/Shanghai",
    "Asia/Tokyo",
    "Asia/Singapore",
    "Asia/Seoul",
    "Asia/Kolkata",
    "Asia/Dubai",
    "Europe/London",
    "Europe/Berlin",
    "Europe/Paris",
    "America/New_York",
    "America/Chicago",
    "America/Denver",
    "America/Los_Angeles",
    "Australia/Sydney",
    "Pacific/Auckland",
    "UTC",
];

/**
 * 获取当前系统的 IANA 时区标识（例如 Asia/Shanghai、America/New_York）。
 */
export function getSystemTimeZone(): string {
    try {
        return Intl.DateTimeFormat().resolvedOptions().timeZone || "UTC";
    } catch {
        return "UTC";
    }
}

/**
 * 获取常用 IANA 时区选项列表，自动将当前系统时区置顶去重。
 */
export function getTimeZoneOptions(systemLabel: string): TimeZoneOption[] {
    const systemTz = getSystemTimeZone();
    const seen = new Set<string>([systemTz]);
    const options: TimeZoneOption[] = [
        { id: systemTz, label: `${systemTz} (${systemLabel})` },
    ];

    for (const tz of PRESET_TIME_ZONES) {
        if (!seen.has(tz)) {
            seen.add(tz);
            options.push({ id: tz, label: tz });
        }
    }

    return options;
}

/**
 * 按当前应用语言与指定时区（默认系统本机时区）格式化 ISO-8601 时间戳。
 */
export function formatDateTime(
    isoString: string,
    locale: AppLocale,
    timeZone?: string | null,
): string {
    const date = new Date(isoString);
    if (Number.isNaN(date.getTime())) {
        return isoString;
    }

    const effectiveTimeZone = timeZone && timeZone.trim() ? timeZone.trim() : getSystemTimeZone();
    try {
        return new Intl.DateTimeFormat(locale, {
            dateStyle: "medium",
            timeStyle: "short",
            timeZone: effectiveTimeZone,
        }).format(date);
    } catch {
        return new Intl.DateTimeFormat(locale, {
            dateStyle: "medium",
            timeStyle: "short",
        }).format(date);
    }
}
