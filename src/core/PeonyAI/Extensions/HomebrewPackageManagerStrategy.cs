// Copyright (c) ShuaiHua Du. All rights reserved.

namespace PeonyAI.Extensions;

/// <summary>
/// 基于 Homebrew（macOS 及安装了 Linuxbrew 的 Linux 环境）的运行环境安装策略。
/// </summary>
public sealed class HomebrewPackageManagerStrategy : IPackageManagerStrategy
{
    /// <inheritdoc />
    public PackageInstallPlan? TryCreateInstallPlan(RuntimeEnvironmentSpec spec, IExecutableLocator executableLocator)
    {
        ArgumentNullException.ThrowIfNull(spec);
        ArgumentNullException.ThrowIfNull(executableLocator);

        if (string.IsNullOrWhiteSpace(spec.BrewFormula))
        {
            return null;
        }

        if (OperatingSystem.IsMacOS())
        {
            string brew = executableLocator.Resolve("brew");
            if (!Path.IsPathRooted(brew) || !File.Exists(brew))
            {
                return null;
            }

            string[] args = spec.BrewIsCask
                ? ["install", "--cask", spec.BrewFormula]
                : ["install", spec.BrewFormula];
            string display = spec.BrewIsCask
                ? $"brew install --cask {spec.BrewFormula}"
                : $"brew install {spec.BrewFormula}";
            return new PackageInstallPlan(brew, args, display);
        }

        if (OperatingSystem.IsLinux() && !spec.BrewIsCask)
        {
            string brew = executableLocator.Resolve("brew");
            if (Path.IsPathRooted(brew) && File.Exists(brew))
            {
                return new PackageInstallPlan(brew, ["install", spec.BrewFormula], $"brew install {spec.BrewFormula}");
            }
        }

        return null;
    }
}
