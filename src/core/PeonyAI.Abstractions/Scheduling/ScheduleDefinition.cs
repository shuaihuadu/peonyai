// Copyright (c) ShuaiHua Du. All rights reserved.

namespace PeonyAI;

/// <summary>
/// 表示一条定时任务计划定义。
/// </summary>
/// <param name="Id">获取定时任务唯一标识。</param>
/// <param name="Name">获取任务名称。</param>
/// <param name="Cadence">获取执行频率表达（如 每天 09:00 / 每周五 17:30）。</param>
/// <param name="AgentId">获取使用的智能体标识。</param>
/// <param name="FolderId">获取目标文件夹标识。</param>
/// <param name="Prompt">获取触发时执行的内容说明。</param>
/// <param name="Enabled">获取是否处于开启状态。</param>
/// <param name="LastRunSummary">获取最近一次执行摘要。</param>
/// <param name="UpdatedAt">获取最后更新时间。</param>
/// <param name="TimeZoneId">获取可选的 IANA 时区标识（例如 <c>Asia/Shanghai</c>、<c>America/New_York</c>）；为空时跟随系统本机时区。</param>
public sealed record ScheduleDefinition(
    string Id,
    string Name,
    string Cadence,
    string AgentId,
    Guid FolderId,
    string Prompt,
    bool Enabled,
    string? LastRunSummary,
    DateTimeOffset UpdatedAt,
    string? TimeZoneId = null);
