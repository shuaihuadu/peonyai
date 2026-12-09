// Copyright (c) ShuaiHua Du. All rights reserved.

namespace PeonyAI.Extensions;

/// <summary>
/// 表示由操作系统包管理器生成的具体安装执行计划。
/// </summary>
/// <param name="Executable">获取包管理器可执行文件路径。</param>
/// <param name="Arguments">获取命令行参数数组。</param>
/// <param name="DisplayCommand">获取用于界面展示的完整命令行文本。</param>
public sealed record PackageInstallPlan(
    string Executable,
    string[] Arguments,
    string DisplayCommand);
