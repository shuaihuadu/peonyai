// Copyright (c) ShuaiHua Du. All rights reserved.

namespace PeonyAI;

/// <summary>
/// 表示一个带 Stdio 双向通信、后台标准错误收集与进程树回收能力的交互式子进程会话契约。
/// </summary>
public interface IInteractiveProcessSession : IAsyncDisposable
{
    /// <summary>
    /// 获取标准输入写入器。
    /// </summary>
    StreamWriter StandardInput { get; }

    /// <summary>
    /// 获取标准输出读取器。
    /// </summary>
    StreamReader StandardOutput { get; }

    /// <summary>
    /// 获取子进程是否已经退出。
    /// </summary>
    bool HasExited { get; }

    /// <summary>
    /// 获取子进程退出码（仅在退出后可读）。
    /// </summary>
    int ExitCode { get; }

    /// <summary>
    /// 获取目前已收集的标准错误输出快照。
    /// </summary>
    /// <returns>去首尾空白后的标准错误文本。</returns>
    string GetStandardErrorSnapshot();

    /// <summary>
    /// 等待子进程退出。
    /// </summary>
    /// <param name="cancellationToken">取消令牌。</param>
    /// <returns>等待任务。</returns>
    Task WaitForExitAsync(CancellationToken cancellationToken = default);

    /// <summary>
    /// 主动终止子进程及其派生进程树。
    /// </summary>
    void KillProcessTree();
}
