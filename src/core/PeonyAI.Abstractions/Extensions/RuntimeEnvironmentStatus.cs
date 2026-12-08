// Copyright (c) ShuaiHua Du. All rights reserved.

namespace PeonyAI.Extensions;

/// <summary>
/// 表示本机单个开发/运行环境工具的探测与配置状态。
/// </summary>
/// <param name="Id">环境标识（如 <c>node</c>、<c>npm</c>、<c>python</c>、<c>dotnet</c>、<c>java</c>、<c>git</c>）。</param>
/// <param name="Name">显示名称。</param>
/// <param name="Description">在 Peony AI 中的用途说明。</param>
/// <param name="IsAvailable">是否可用。</param>
/// <param name="Version">探测到的版本号。</param>
/// <param name="ResolvedPath">当前生效的可执行文件路径。</param>
/// <param name="CustomPath">用户手动配置的自定义可执行文件路径。</param>
/// <param name="CanInstall">当前系统是否支持一键安装。</param>
/// <param name="InstallHint">建议的安装命令或提示。</param>
/// <param name="DownloadUrl">官方下载页地址。</param>
public sealed record RuntimeEnvironmentStatus(
    string Id,
    string Name,
    string Description,
    bool IsAvailable,
    string? Version,
    string? ResolvedPath,
    string? CustomPath,
    bool CanInstall,
    string? InstallHint,
    string DownloadUrl);
