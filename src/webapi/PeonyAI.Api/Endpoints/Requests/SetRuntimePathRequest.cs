// Copyright (c) ShuaiHua Du. All rights reserved.

namespace PeonyAI.Endpoints.Requests;

/// <summary>
/// 设置或清除指定本机运行环境自定义路径的请求体。
/// </summary>
/// <param name="Path">自定义可执行文件或目录绝对路径；为空时恢复自动探测。</param>
public sealed record SetRuntimePathRequest(string? Path);
