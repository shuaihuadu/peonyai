// Copyright (c) ShuaiHua Du. All rights reserved.

namespace PeonyAI.Endpoints.Requests;

/// <summary>
/// 表示在已有任务中继续追问的请求体。
/// </summary>
/// <param name="Prompt">获取追问内容。</param>
/// <param name="ContextFiles">获取新引用的文件相对路径列表。</param>
/// <param name="ExpectedWorkspace">获取发送方确认的目录；未传时沿用服务端选择。</param>
public sealed record SendTaskMessageRequest(
    string Prompt,
    IReadOnlyList<string>? ContextFiles = null,
    SendTaskMessageRequest.WorkspaceSelection? ExpectedWorkspace = null)
{
    /// <summary>
    /// 表示用户明确选定的工作文件夹。
    /// </summary>
    /// <param name="FolderId">目录标识；必须传入，显式为空表示不使用文件夹。</param>
    public sealed record WorkspaceSelection([property: JsonRequired] Guid? FolderId);
}
