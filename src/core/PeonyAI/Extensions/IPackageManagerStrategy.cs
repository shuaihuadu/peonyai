// Copyright (c) ShuaiHua Du. All rights reserved.

namespace PeonyAI.Extensions;

/// <summary>
/// 表示操作系统级包管理器（如 Homebrew、Winget）的规划策略接口。
/// </summary>
public interface IPackageManagerStrategy
{
    /// <summary>
    /// 尝试为指定运行环境规格生成安装计划；当前平台不支持或未安装该包管理器时返回 <see langword="null"/>。
    /// </summary>
    /// <param name="spec">目标运行环境规格。</param>
    /// <param name="executableLocator">可执行文件定位器。</param>
    /// <returns>可执行的安装计划，或 <see langword="null"/>。</returns>
    PackageInstallPlan? TryCreateInstallPlan(RuntimeEnvironmentSpec spec, IExecutableLocator executableLocator);
}
