// Copyright (c) ShuaiHua Du. All rights reserved.

using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Logging.Abstractions;

namespace PeonyAI;

/// <summary>
/// 执行单条定时任务计划并将结果摘要持久化到 `schedule_runs` 表。
/// </summary>
/// <param name="folders">文件夹仓储。</param>
/// <param name="agentResolver">业务智能体解析服务。</param>
/// <param name="profileRepository">用户身份仓储。</param>
/// <param name="tasks">任务仓储。</param>
/// <param name="schedules">定时计划仓储。</param>
/// <param name="coordinator">任务执行与事件持久化协调器。</param>
/// <param name="logger">记录无法启动的定时任务。</param>
public sealed class ScheduleExecutor(
    IFolderRepository folders,
    AgentResolver agentResolver,
    IProfileRepository profileRepository,
    ITaskRepository tasks,
    IScheduleRepository schedules,
    TaskExecutionCoordinator coordinator,
    ILogger<ScheduleExecutor> logger)
{
    private readonly ConcurrentDictionary<Guid, ScheduleRunRecord> _activeRuns = new();

    /// <summary>
    /// 创建不输出运行日志的定时任务执行器。
    /// </summary>
    /// <param name="folders">文件夹仓储。</param>
    /// <param name="agentResolver">业务智能体解析服务。</param>
    /// <param name="profileRepository">用户身份仓储。</param>
    /// <param name="tasks">任务仓储。</param>
    /// <param name="schedules">定时计划仓储。</param>
    /// <param name="coordinator">任务执行与事件持久化协调器。</param>
    public ScheduleExecutor(IFolderRepository folders, AgentResolver agentResolver, IProfileRepository profileRepository,
        ITaskRepository tasks, IScheduleRepository schedules, TaskExecutionCoordinator coordinator)
        : this(folders, agentResolver, profileRepository, tasks, schedules, coordinator, NullLogger<ScheduleExecutor>.Instance)
    {
    }

    /// <summary>
    /// 列出当前宿主实际执行中的定时任务。
    /// </summary>
    /// <returns>按开始时间倒序排序的执行记录。</returns>
    public IReadOnlyList<ScheduleRunRecord> ListActiveRuns() =>
        [.. this._activeRuns.Values.OrderByDescending(static run => run.ExecutedAt)];

    /// <summary>
    /// 立即执行指定定时任务计划。
    /// </summary>
    /// <param name="schedule">定时任务定义。</param>
    /// <param name="cancellationToken">取消令牌。</param>
    /// <returns>已保存的执行记录，包括未能启动的计划。</returns>
    /// <remarks>
    /// 目标目录或智能体不可用时，不创建任务，只保存失败记录。
    /// 任务启动后，即使执行已取消，也会保存最终结果，供执行历史查询。
    /// </remarks>
    public async Task<ScheduleRunRecord> ExecuteAsync(
        ScheduleDefinition schedule,
        CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(schedule);

        FolderInfo? folder = await folders.GetFolderAsync(schedule.FolderId, cancellationToken).ConfigureAwait(false);
        if (folder is null || !Directory.Exists(folder.Path))
        {
            return await this.RecordStartFailureAsync(
                schedule.Id,
                "folder_unavailable",
                "Target folder does not exist.",
                cancellationToken).ConfigureAwait(false);
        }

        (IAgentAdapter? adapter, string? defaultProviderId, string? defaultModelId) = await agentResolver.ResolveAsync(schedule.AgentId, cancellationToken).ConfigureAwait(false);
        if (adapter is null)
        {
            return await this.RecordStartFailureAsync(
                schedule.Id,
                "agent_unavailable",
                $"Agent '{schedule.AgentId}' is not available.",
                cancellationToken).ConfigureAwait(false);
        }

        IReadOnlyList<UserProfile> profiles = await profileRepository.ListProfilesAsync(cancellationToken).ConfigureAwait(false);
        UserProfile? activeProfile = profiles.FirstOrDefault(static p => p.IsActive) ?? profiles.FirstOrDefault();
        string? profileContext = activeProfile is null
            ? null
            : $"{activeProfile.Name} ({activeProfile.Role}, tone={activeProfile.Tone}): {activeProfile.Bio}";

        TaskRecord task = await tasks.CreateTaskAsync(
            folder.Id,
            $"[定时] {schedule.Name}".Trim(),
            schedule.AgentId,
            AgentExecutionMode.AutoHandle,
            "running",
            cancellationToken).ConfigureAwait(false);

        AgentRunRequest request = new(
            task.Id,
            folder.Path,
            schedule.Prompt,
            AgentExecutionMode.AutoHandle,
            defaultProviderId,
            defaultModelId,
            profileContext);

        ScheduleRunRecord run = new(NewRunId(), schedule.Id, "running", string.Empty, DateTimeOffset.UtcNow, task.Id);
        this._activeRuns[task.Id] = run;
        try
        {
            StringBuilder output = new();
            (string taskStatus, string? errorMessage) = await coordinator.RunAsync(
                request, adapter, schedule.AgentId, delta => output.Append(delta), cancellationToken).ConfigureAwait(false);
            string status = taskStatus == "completed" ? "success" : taskStatus;
            string summary = status == "success" ? BuildSummary(output.ToString()) : errorMessage ?? "Execution failed.";
            ScheduleRunRecord completed = run with { Status = status, Summary = summary, ExecutedAt = DateTimeOffset.UtcNow };
            return await schedules.RecordScheduleRunAsync(completed, summary, completed.ExecutedAt, CancellationToken.None).ConfigureAwait(false);
        }
        finally
        {
            this._activeRuns.TryRemove(task.Id, out _);
        }
    }

    private async Task<ScheduleRunRecord> RecordStartFailureAsync(
        string scheduleId, string reason, string summary, CancellationToken cancellationToken = default)
    {
        ScheduleRunRecord run = new(NewRunId(), scheduleId, "failed", summary, DateTimeOffset.UtcNow);
        ScheduleRunRecord saved = await schedules.RecordScheduleRunAsync(run, summary, run.ExecutedAt, cancellationToken).ConfigureAwait(false);
        logger.LogWarning("Schedule {ScheduleId} could not start: {Reason}.", scheduleId, reason);
        return saved;
    }

    private static string NewRunId() => $"run-{Guid.CreateVersion7():N}";

    private static string BuildSummary(string text)
    {
        string trimmed = text.Trim().ReplaceLineEndings(" ");
        if (string.IsNullOrEmpty(trimmed))
        {
            return "已完成执行";
        }

        return trimmed.Length > 120 ? trimmed[..120] + "…" : trimmed;
    }
}
