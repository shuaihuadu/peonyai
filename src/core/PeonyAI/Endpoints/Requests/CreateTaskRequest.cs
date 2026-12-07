// Copyright (c) ShuaiHua Du. All rights reserved.

using PeonyAI.Abstractions.Agents;

namespace PeonyAI.Endpoints.Requests;

/// <summary>
/// 表示新建并启动任务的请求体。
/// </summary>
/// <param name="FolderId">获取绑定文件夹标识。</param>
/// <param name="Prompt">获取任务需求说明。</param>
/// <param name="AgentId">获取智能体标识（默认 peony）。</param>
/// <param name="ExecutionMode">获取协作模式。</param>
/// <param name="ModelProviderId">获取模型提供方标识。</param>
/// <param name="ModelId">获取模型名称。</param>
/// <param name="ContextFiles">获取引用的文件相对路径列表。</param>
public sealed record CreateTaskRequest(
    Guid FolderId,
    string Prompt,
    string? AgentId = null,
    ExecutionMode ExecutionMode = ExecutionMode.AskBeforeEdit,
    string? ModelProviderId = null,
    string? ModelId = null,
    IReadOnlyList<string>? ContextFiles = null);
