// Copyright (c) ShuaiHua Du. All rights reserved.

namespace PeonyAI.Extensions;

/// <summary>
/// 表示执行本机运行环境一键安装后的结果。
/// </summary>
/// <param name="Success">是否安装成功。</param>
/// <param name="Id">目标环境标识。</param>
/// <param name="Message">面向用户的结果说明。</param>
/// <param name="Command">实际执行的安装命令摘要。</param>
/// <param name="Output">安装命令输出尾部摘要。</param>
public sealed record RuntimeInstallResult(
    bool Success,
    string Id,
    string Message,
    string? Command = null,
    string? Output = null);
