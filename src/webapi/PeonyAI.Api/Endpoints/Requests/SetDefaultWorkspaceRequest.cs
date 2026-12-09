// Copyright (c) ShuaiHua Du. All rights reserved.

namespace PeonyAI.Endpoints.Requests;

/// <summary>
/// 设置或清除默认工作区目录的请求体。
/// </summary>
/// <param name="Path">默认工作区本机绝对路径；为空时表示清除默认工作区。</param>
public sealed record SetDefaultWorkspaceRequest(string? Path);
