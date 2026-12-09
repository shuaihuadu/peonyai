// Copyright (c) ShuaiHua Du. All rights reserved.

namespace PeonyAI.Extensions;

/// <summary>
/// 基于 Windows Winget 的运行环境安装策略。
/// </summary>
public sealed class WingetPackageManagerStrategy : IPackageManagerStrategy
{
    /// <inheritdoc />
    public PackageInstallPlan? TryCreateInstallPlan(RuntimeEnvironmentSpec spec, IExecutableLocator executableLocator)
    {
        ArgumentNullException.ThrowIfNull(spec);
        ArgumentNullException.ThrowIfNull(executableLocator);

        if (!OperatingSystem.IsWindows() || string.IsNullOrWhiteSpace(spec.WingetId))
        {
            return null;
        }

        string winget = executableLocator.Resolve("winget");
        if (!Path.IsPathRooted(winget) || !File.Exists(winget))
        {
            return null;
        }

        string[] args =
        [
            "install",
            "--id",
            spec.WingetId,
            "--exact",
            "--silent",
            "--accept-package-agreements",
            "--accept-source-agreements",
        ];
        return new PackageInstallPlan(winget, args, $"winget install --id {spec.WingetId} -e");
    }
}
