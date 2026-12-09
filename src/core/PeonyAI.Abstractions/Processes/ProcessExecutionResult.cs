// Copyright (c) ShuaiHua Du. All rights reserved.

namespace PeonyAI.Abstractions.Processes;

/// <summary>
/// 表示一次外部命令执行的完整结果。
/// </summary>
/// <param name="ExitCode">进程退出码；超时或启动失败时为 -1。</param>
/// <param name="StandardOutput">标准输出文本。</param>
/// <param name="StandardError">标准错误文本。</param>
/// <param name="TimedOut">是否因超时被终止。</param>
public sealed record ProcessExecutionResult(
    int ExitCode,
    string StandardOutput,
    string StandardError,
    bool TimedOut = false);
