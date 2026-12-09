// Copyright (c) ShuaiHua Du. All rights reserved.

namespace PeonyAI.Extensions;

/// <summary>
/// 描述一种受支持的本机开发/运行环境的探测与包管理器安装元数据。
/// </summary>
/// <param name="Id">获取环境唯一标识（如 node / npm / python）。</param>
/// <param name="Name">获取展示名称。</param>
/// <param name="Description">获取环境用途说明。</param>
/// <param name="CommandNames">获取可执行命令候选名称列表。</param>
/// <param name="VersionArguments">获取版本探测参数。</param>
/// <param name="DownloadUrl">获取官方下载页地址。</param>
/// <param name="BrewFormula">获取 Homebrew formula 或 cask 名称。</param>
/// <param name="WingetId">获取 Windows Winget 包标识。</param>
/// <param name="AptPackage">获取 Linux APT 包名称。</param>
/// <param name="BrewIsCask">获取 Homebrew 安装是否需要使用 <c>--cask</c>。</param>
public sealed record RuntimeEnvironmentSpec(
    string Id,
    string Name,
    string Description,
    string[] CommandNames,
    string VersionArguments,
    string DownloadUrl,
    string? BrewFormula,
    string? WingetId,
    string? AptPackage,
    bool BrewIsCask = false);
