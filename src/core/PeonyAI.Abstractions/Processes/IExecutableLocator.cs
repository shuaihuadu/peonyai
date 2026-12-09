// Copyright (c) ShuaiHua Du. All rights reserved.

namespace PeonyAI.Abstractions.Processes;

/// <summary>
/// 提供跨平台外部命令行可执行文件解析与首选路径注册能力。
/// </summary>
public interface IExecutableLocator
{
    /// <summary>
    /// 注册指定命令的首选绝对路径（例如通过内置安装器刚安装的最新版 CLI），避免被系统 PATH 中靠前的旧版本遮蔽。
    /// </summary>
    /// <param name="commandName">命令名称（如 claude / codex / copilot / pi / agy）。</param>
    /// <param name="executablePath">可执行文件的绝对路径。</param>
    void RegisterPreferred(string commandName, string executablePath);

    /// <summary>
    /// 清除指定命令的首选路径覆盖。
    /// </summary>
    /// <param name="commandName">命令名称。</param>
    void ClearPreferred(string commandName);

    /// <summary>
    /// 在首选路径、系统 PATH 与常见用户安装目录中解析可执行文件路径。
    /// </summary>
    /// <param name="commandName">命令名称或绝对路径。</param>
    /// <returns>找到的绝对路径；未找到时返回原始命令名。</returns>
    string Resolve(string commandName);
}
