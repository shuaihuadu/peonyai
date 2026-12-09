// Copyright (c) ShuaiHua Du. All rights reserved.

namespace PeonyAI.Abstractions.Processes;

/// <summary>
/// 封装一个带 Stdio 双向通信、后台标准错误收集与进程树回收能力的交互式子进程会话。
/// </summary>
public sealed class InteractiveProcessSession : IAsyncDisposable
{
    private readonly Process _process;
    private readonly StringBuilder _stderrBuffer;
    private readonly Task _stderrDrainTask;
    private readonly CancellationTokenRegistration _cancelRegistration;
    private bool _disposed;

    /// <summary>
    /// 初始化 <see cref="InteractiveProcessSession"/> 类的新实例。
    /// </summary>
    /// <param name="process">已启动的子进程。</param>
    /// <param name="cancellationToken">关联的外部取消令牌。</param>
    internal InteractiveProcessSession(Process process, CancellationToken cancellationToken)
    {
        this._process = process;
        this._stderrBuffer = new StringBuilder();
        this._cancelRegistration = cancellationToken.Register(() => ExternalProcessRunner.TryKillProcessTree(this._process));
        this._stderrDrainTask = Task.Run(
            async () =>
            {
                try
                {
                    string err = await this._process.StandardError.ReadToEndAsync(CancellationToken.None).ConfigureAwait(false);
                    if (!string.IsNullOrWhiteSpace(err))
                    {
                        lock (this._stderrBuffer)
                        {
                            this._stderrBuffer.Append(err);
                        }
                    }
                }
                catch (Exception)
                {
                    // Ignore stderr drain failures during process teardown.
                }
            },
            CancellationToken.None);
    }

    /// <summary>
    /// 获取标准输入写入器。
    /// </summary>
    public StreamWriter StandardInput => this._process.StandardInput;

    /// <summary>
    /// 获取标准输出读取器。
    /// </summary>
    public StreamReader StandardOutput => this._process.StandardOutput;

    /// <summary>
    /// 获取子进程是否已经退出。
    /// </summary>
    public bool HasExited => this._process.HasExited;

    /// <summary>
    /// 获取子进程退出码（仅在退出后可读）。
    /// </summary>
    public int ExitCode => this._process.ExitCode;

    /// <summary>
    /// 获取目前已收集的标准错误输出快照。
    /// </summary>
    /// <returns>去首尾空白后的标准错误文本。</returns>
    public string GetStandardErrorSnapshot()
    {
        lock (this._stderrBuffer)
        {
            return this._stderrBuffer.ToString().Trim();
        }
    }

    /// <summary>
    /// 等待子进程退出。
    /// </summary>
    /// <param name="cancellationToken">取消令牌。</param>
    /// <returns>等待任务。</returns>
    public Task WaitForExitAsync(CancellationToken cancellationToken = default)
    {
        return this._process.WaitForExitAsync(cancellationToken);
    }

    /// <summary>
    /// 主动终止子进程及其派生进程树。
    /// </summary>
    public void KillProcessTree()
    {
        ExternalProcessRunner.TryKillProcessTree(this._process);
    }

    /// <inheritdoc />
    public async ValueTask DisposeAsync()
    {
        if (this._disposed)
        {
            return;
        }

        this._disposed = true;
        await this._cancelRegistration.DisposeAsync().ConfigureAwait(false);
        this.KillProcessTree();
        try
        {
            await this._stderrDrainTask.ConfigureAwait(false);
        }
        catch (Exception)
        {
            // Ignore teardown errors.
        }

        this._process.Dispose();
    }
}
