// Copyright (c) ShuaiHua Du. All rights reserved.

namespace PeonyAI.Endpoints.Requests;

/// <summary>
/// 表示绑定本地文件夹的请求体。
/// </summary>
/// <param name="Path">获取目标文件夹的本机路径。</param>
/// <param name="Name">获取可选展示名称。</param>
public sealed record CreateFolderRequest(string Path, string? Name = null);
