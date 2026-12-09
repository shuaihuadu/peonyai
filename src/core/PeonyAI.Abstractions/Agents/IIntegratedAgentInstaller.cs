// Copyright (c) ShuaiHua Du. All rights reserved.

namespace PeonyAI;

/// <summary>
/// 表示单一外部智能体安装方式（如 npm 全局包、官方安装脚本等）的策略接口。
/// </summary>
public interface IIntegratedAgentInstaller
{
    /// <summary>
    /// 判断当前策略是否支持处理指定安装描述符。
    /// </summary>
    /// <param name="descriptor">运行时安装包描述符。</param>
    /// <returns>支持返回 <see langword="true"/>。</returns>
    bool CanHandle(IntegratedAgentPackageDescriptor descriptor);

    /// <summary>
    /// 执行安装或升级操作。
    /// </summary>
    /// <param name="descriptor">运行时安装包描述符。</param>
    /// <param name="cancellationToken">取消令牌。</param>
    /// <returns>安装结果以及可选的已安装可执行文件绝对路径（用于固定首选路径）。</returns>
    Task<(IntegratedAgentInstallResult Result, string? InstalledExecutablePath)> InstallAsync(IntegratedAgentPackageDescriptor descriptor, CancellationToken cancellationToken = default);

    /// <summary>
    /// 查询远端最新版本号。
    /// </summary>
    /// <param name="descriptor">运行时安装包描述符。</param>
    /// <param name="cancellationToken">取消令牌。</param>
    /// <returns>最新语义化版本号；查询失败时返回 <see langword="null"/>。</returns>
    Task<string?> FetchLatestVersionAsync(IntegratedAgentPackageDescriptor descriptor, CancellationToken cancellationToken = default);
}
