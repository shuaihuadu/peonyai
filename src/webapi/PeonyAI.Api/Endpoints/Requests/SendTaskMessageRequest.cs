// Copyright (c) ShuaiHua Du. All rights reserved.

namespace PeonyAI.Endpoints.Requests;

/// <summary>
/// 表示在已有任务中继续追问的请求体。
/// </summary>
/// <param name="Prompt">获取追问内容。</param>
/// <param name="ContextFiles">获取新引用的文件相对路径列表。</param>
public sealed record SendTaskMessageRequest(
    string Prompt,
    IReadOnlyList<string>? ContextFiles = null);
