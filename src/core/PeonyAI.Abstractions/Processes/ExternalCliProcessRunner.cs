// Copyright (c) ShuaiHua Du. All rights reserved.

namespace PeonyAI.Abstractions.Processes;

/// <summary>
/// 为外部 Agent 运行时与本地 MCP 子进程提供跨平台可执行文件探测、Stdio 流式读取与进程树回收的静态兼容门面。
/// 新代码优先通过依赖注入使用 <see cref="IExternalProcessRunner"/> 与 <see cref="IExecutableLocator"/>。
/// </summary>
public static class ExternalCliProcessRunner
{
    /// <summary>
    /// 注册指定命令的首选绝对路径（例如通过内置安装器刚安装的最新版 CLI），避免被系统 PATH 中靠前的旧版本遮蔽。
    /// </summary>
    /// <param name="commandName">命令名称（如 claude / codex / copilot / pi / agy）。</param>
    /// <param name="executablePath">可执行文件的绝对路径。</param>
    public static void RegisterPreferredExecutable(string commandName, string executablePath)
    {
        DefaultExecutableLocator.Shared.RegisterPreferred(commandName, executablePath);
    }

    /// <summary>
    /// 清除指定命令的首选路径覆盖。
    /// </summary>
    /// <param name="commandName">命令名称。</param>
    public static void ClearPreferredExecutable(string commandName)
    {
        DefaultExecutableLocator.Shared.ClearPreferred(commandName);
    }

    /// <summary>
    /// 在系统 PATH 与常见用户安装目录中解析可执行文件路径。
    /// </summary>
    /// <param name="commandName">命令名称（如 codex / claude / copilot / pi）。</param>
    /// <returns>找到的绝对路径；未找到时返回原始命令名。</returns>
    public static string ResolveExecutable(string commandName)
    {
        return DefaultExecutableLocator.Shared.Resolve(commandName);
    }

    /// <summary>
    /// 探测本机 CLI 是否可用并返回版本号。
    /// </summary>
    /// <param name="commandName">命令名称。</param>
    /// <param name="versionArguments">版本查询参数（如 --version）。</param>
    /// <param name="missingMessage">未安装时的提示文案。</param>
    /// <param name="cancellationToken">取消令牌。</param>
    /// <returns>探测结果。</returns>
    public static Task<AgentAvailability> ProbeAsync(
        string commandName,
        string versionArguments,
        string missingMessage,
        CancellationToken cancellationToken = default)
    {
        return ExternalProcessRunner.Shared.ProbeAsync(commandName, versionArguments, missingMessage, cancellationToken);
    }

    /// <summary>
    /// 启动外部 CLI 子进程并按行流式读取标准输出，同时异步收集标准错误并在取消时回收整个进程树。
    /// </summary>
    /// <param name="commandName">命令名称。</param>
    /// <param name="arguments">参数列表。</param>
    /// <param name="workingDirectory">工作目录。</param>
    /// <param name="stderrBuffer">用于收集标准错误日志的缓冲区。</param>
    /// <param name="cancellationToken">取消令牌。</param>
    /// <returns>标准输出逐行异步流。</returns>
    public static IAsyncEnumerable<string> StreamLinesAsync(
        string commandName,
        IReadOnlyList<string> arguments,
        string workingDirectory,
        StringBuilder stderrBuffer,
        CancellationToken cancellationToken = default)
    {
        return ExternalProcessRunner.Shared.StreamLinesAsync(commandName, arguments, workingDirectory, stderrBuffer, environmentVariables: null, cancellationToken);
    }

    /// <summary>
    /// 启动外部 CLI 子进程并注入可选环境变量，按行流式读取标准输出并在取消时回收整个进程树。
    /// </summary>
    /// <param name="commandName">命令名称。</param>
    /// <param name="arguments">参数列表。</param>
    /// <param name="workingDirectory">工作目录。</param>
    /// <param name="stderrBuffer">用于收集标准错误日志的缓冲区。</param>
    /// <param name="environmentVariables">可选的子进程环境变量覆盖项。</param>
    /// <param name="cancellationToken">取消令牌。</param>
    /// <returns>标准输出逐行异步流。</returns>
    public static IAsyncEnumerable<string> StreamLinesAsync(
        string commandName,
        IReadOnlyList<string> arguments,
        string workingDirectory,
        StringBuilder stderrBuffer,
        IReadOnlyDictionary<string, string>? environmentVariables,
        CancellationToken cancellationToken = default)
    {
        return ExternalProcessRunner.Shared.StreamLinesAsync(commandName, arguments, workingDirectory, stderrBuffer, environmentVariables, cancellationToken);
    }

    /// <summary>
    /// 安全终止子进程及其派生进程树。
    /// </summary>
    /// <param name="process">目标进程。</param>
    public static void TryKillProcessTree(Process process)
    {
        ExternalProcessRunner.TryKillProcessTree(process);
    }
}
