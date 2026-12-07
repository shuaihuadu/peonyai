// Copyright (c) ShuaiHua Du. All rights reserved.

using PeonyAI.Abstractions.Agents;

namespace PeonyAI.Storage;

/// <summary>
/// 表示存储在本地 SQLite 中的任务主记录。
/// </summary>
/// <param name="Id">获取任务唯一标识。</param>
/// <param name="FolderId">获取绑定的文件夹标识。</param>
/// <param name="Title">获取任务标题。</param>
/// <param name="AgentId">获取执行该任务的智能体标识。</param>
/// <param name="ExecutionMode">获取协作与权限模式。</param>
/// <param name="Status">获取当前任务状态（running / approval / completed / failed / cancelled）。</param>
/// <param name="ExternalSessionId">获取外部运行时的会话续跑标识。</param>
/// <param name="CreatedAt">获取创建时间。</param>
/// <param name="UpdatedAt">获取最后更新时间。</param>
public sealed record TaskRecord(
    Guid Id,
    Guid FolderId,
    string Title,
    string AgentId,
    ExecutionMode ExecutionMode,
    string Status,
    string? ExternalSessionId,
    DateTimeOffset CreatedAt,
    DateTimeOffset UpdatedAt);
