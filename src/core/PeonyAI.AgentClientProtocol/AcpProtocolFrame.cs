// Copyright (c) ShuaiHua Du. All rights reserved.

using System.Text.Json;
using PeonyAI.Abstractions.Agents;

namespace PeonyAI.AgentClientProtocol;

/// <summary>
/// 表示解析单行 ACP JSON-RPC 2.0 帧后的结构化结果。
/// </summary>
/// <param name="Events">可立即向外发出的统一智能体事件。</param>
/// <param name="PermissionPrompt">如果是 <c>session/request_permission</c> 双向请求，则返回对应审批提示。</param>
/// <param name="ClientRequestId">如果是客户端需处理的其他双向请求（如 <c>fs/read_text_file</c>），返回其请求编号。</param>
/// <param name="ClientRequestMethod">客户端需处理的双向请求方法名。</param>
/// <param name="ClientRequestParams">客户端需处理的双向请求参数。</param>
/// <param name="ResponseId">如果是对客户端请求的 JSON-RPC 响应，返回对应请求编号。</param>
/// <param name="ResponseResult">JSON-RPC 成功响应结果。</param>
/// <param name="ResponseErrorMessage">JSON-RPC 错误响应说明。</param>
public sealed record AcpProtocolFrame(
    IReadOnlyList<AgentRunEvent> Events,
    AcpPermissionPrompt? PermissionPrompt,
    JsonElement? ClientRequestId,
    string? ClientRequestMethod,
    JsonElement? ClientRequestParams,
    long? ResponseId,
    JsonElement? ResponseResult,
    string? ResponseErrorMessage);
