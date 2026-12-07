// Copyright (c) ShuaiHua Du. All rights reserved.

namespace PeonyAI.Storage;

/// <summary>
/// 表示持久化在本地 SQLite 中的任务流式事件条目。
/// </summary>
/// <param name="Seq">获取单调递增的事件序号。</param>
/// <param name="TaskId">获取所属任务标识。</param>
/// <param name="EventType">获取事件类型标识。</param>
/// <param name="PayloadJson">获取事件载荷的 JSON 文本。</param>
/// <param name="CreatedAt">获取记录时间。</param>
public sealed record TaskEventRecord(
    long Seq,
    Guid TaskId,
    string EventType,
    string PayloadJson,
    DateTimeOffset CreatedAt);
