// Copyright (c) ShuaiHua Du. All rights reserved.

using System.Text.Json;

namespace PeonyAI.AgentClientProtocol;

/// <summary>
/// 表示从 ACP 服务端收到的 <c>session/request_permission</c> 审批请求。
/// </summary>
/// <param name="RpcRequestId">需要回写 JSON-RPC 响应的原始请求编号。</param>
/// <param name="SessionId">所属 ACP 会话标识。</param>
/// <param name="ToolCallId">工具调用标识。</param>
/// <param name="ActionTitle">面向用户的操作标题。</param>
/// <param name="Summary">操作摘要说明。</param>
/// <param name="Options">ACP 服务端提供的权限选项列表。</param>
public sealed record AcpPermissionPrompt(
    JsonElement RpcRequestId,
    string SessionId,
    string ToolCallId,
    string ActionTitle,
    string Summary,
    IReadOnlyList<AcpPermissionOption> Options);
