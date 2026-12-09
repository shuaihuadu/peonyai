// Copyright (c) ShuaiHua Du. All rights reserved.

namespace PeonyAI.Abstractions.Processes;

/// <summary>
/// 提供跨平台外部子进程的探测、一次性执行、逐行流式读取和交互式 Stdio 会话启动能力。
/// </summary>
public interface IExternalProcessRunner
{
    /// <summary>
    /// 获取关联的可执行文件定位器。
    /// </summary>
    IExecutableLocator ExecutableLocator { get; }

    /// <summary>
    /// 探测本机 CLI 是否可用并返回版本号。
    /// </summary>
    /// <param name="commandName">命令名称或绝对路径。</param>
    /// <param name="versionArguments">版本查询参数（如 --version）。</param>
    /// <param name="missingMessage">未安装时的提示文案。</param>
    /// <param name="cancellationToken">取消令牌。</param>
    /// <returns>探测结果。</returns>
    Task<AgentAvailability> ProbeAsync(
        string commandName,
        string versionArguments,
        string missingMessage,
        CancellationToken cancellationToken = default);

    /// <summary>
    /// 执行一次性外部命令并收集退出码、标准输出与标准错误。
    /// </summary>
    /// <param name="commandName">命令名称或绝对路径。</param>
    /// <param name="arguments">参数列表。</param>
    /// <param name="workingDirectory">可选工作目录。</param>
    /// <param name="environmentVariables">可选环境变量覆盖。</param>
    /// <param name="timeout">可选超时时长。</param>
    /// <param name="cancellationToken">取消令牌。</param>
    /// <returns>进程执行结果。</returns>
    Task<ProcessExecutionResult> RunAsync(
        string commandName,
        IReadOnlyList<string> arguments,
        string? workingDirectory = null,
        IReadOnlyDictionary<string, string>? environmentVariables = null,
        TimeSpan? timeout = null,
        CancellationToken cancellationToken = default);

    /// <summary>
    /// 启动外部 CLI 子进程并按行流式读取标准输出，同时异步收集标准错误并在取消时回收整个进程树。
    /// </summary>
    /// <param name="commandName">命令名称或绝对路径。</param>
    /// <param name="arguments">参数列表。</param>
    /// <param name="workingDirectory">工作目录。</param>
    /// <param name="stderrBuffer">用于收集标准错误日志的缓冲区。</param>
    /// <param name="environmentVariables">可选子进程环境变量覆盖项。</param>
    /// <param name="cancellationToken">取消令牌。</param>
    /// <returns>标准输出逐行异步流。</returns>
    IAsyncEnumerable<string> StreamLinesAsync(
        string commandName,
        IReadOnlyList<string> arguments,
        string workingDirectory,
        StringBuilder stderrBuffer,
        IReadOnlyDictionary<string, string>? environmentVariables = null,
        CancellationToken cancellationToken = default);

    /// <summary>
    /// 启动一个可双向 Stdio 通信的交互式子进程会话（适用于 JSON-RPC / ACP 等常驻协议进程）。
    /// </summary>
    /// <param name="commandName">命令名称或绝对路径。</param>
    /// <param name="arguments">参数列表。</param>
    /// <param name="workingDirectory">工作目录。</param>
    /// <param name="environmentVariables">可选子进程环境变量覆盖项。</param>
    /// <param name="cancellationToken">关联取消令牌。</param>
    /// <returns>已启动的交互式进程会话。</returns>
    InteractiveProcessSession StartInteractive(
        string commandName,
        IReadOnlyList<string> arguments,
        string workingDirectory,
        IReadOnlyDictionary<string, string>? environmentVariables = null,
        CancellationToken cancellationToken = default);
}
