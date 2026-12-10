// Copyright (c) ShuaiHua Du. All rights reserved.

namespace PeonyAI;

/// <summary>
/// 执行单条定时任务计划并将结果摘要持久化到 `schedule_runs` 表。
/// </summary>
/// <param name="folders">文件夹仓储。</param>
/// <param name="agents">自定义智能体仓储。</param>
/// <param name="profileRepository">用户身份仓储。</param>
/// <param name="tasks">任务仓储。</param>
/// <param name="schedules">定时计划仓储。</param>
/// <param name="agentRegistry">智能体适配器注册表。</param>
/// <param name="environmentResolver">可选的外部运行时环境变量解析器。</param>
public sealed class ScheduleExecutor(
    IFolderRepository folders,
    IUserDefinedAgentRepository agents,
    IProfileRepository profileRepository,
    ITaskRepository tasks,
    IScheduleRepository schedules,
    AgentRegistry agentRegistry,
    ExternalAgentEnvironmentResolver? environmentResolver = null)
{
    /// <summary>
    /// 立即执行指定定时任务计划。
    /// </summary>
    /// <param name="schedule">定时任务定义。</param>
    /// <param name="cancellationToken">取消令牌。</param>
    /// <returns>落库的执行历史记录。</returns>
    public async Task<ScheduleRunRecord> ExecuteAsync(
        ScheduleDefinition schedule,
        CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(schedule);

        FolderInfo? folder = await folders.GetFolderAsync(schedule.FolderId, cancellationToken).ConfigureAwait(false);
        if (folder is null || !Directory.Exists(folder.Path))
        {
            return await this.RecordResultAsync(
                schedule.Id,
                "failed",
                "Target folder does not exist.",
                cancellationToken).ConfigureAwait(false);
        }

        IReadOnlyList<UserDefinedAgent> userDefinedAgents = await agents.ListUserDefinedAgentsAsync(cancellationToken).ConfigureAwait(false);
        UserDefinedAgent? userDefinedAgent = userDefinedAgents.FirstOrDefault(a =>
            string.Equals(a.Id, schedule.AgentId, StringComparison.OrdinalIgnoreCase));
        IAgentAdapter? adapter = agentRegistry.FindById(userDefinedAgent is not null ? "peony" : schedule.AgentId)
            ?? agentRegistry.FindById("peony");
        if (adapter is null)
        {
            return await this.RecordResultAsync(
                schedule.Id,
                "failed",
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
            userDefinedAgent?.ModelProviderId,
            userDefinedAgent?.ModelId,
            userDefinedAgent,
            profileContext);

        StringBuilder output = new();
        string status = "success";
        string? errorMessage = null;

        try
        {
            AgentRunRequest effectiveRequest = request;
            if (environmentResolver is not null)
            {
                IReadOnlyDictionary<string, string>? envVars = await environmentResolver
                    .ResolveAsync(adapter.Descriptor.Id, request, cancellationToken)
                    .ConfigureAwait(false);
                if (envVars is not null)
                {
                    effectiveRequest = request with { EnvironmentVariables = envVars };
                }
            }

            await foreach (AgentRunEvent evt in adapter.RunAsync(effectiveRequest, cancellationToken).ConfigureAwait(false))
            {
                if (evt is TextDeltaEvent delta)
                {
                    output.Append(delta.Delta);
                }
                else if (evt is RunFailedEvent failed)
                {
                    status = "failed";
                    errorMessage = failed.Message;
                }
            }
        }
        catch (Exception ex)
        {
            status = "failed";
            errorMessage = ex.Message;
        }

        await tasks.UpdateTaskStateAsync(task.Id, status == "success" ? "completed" : "failed", null, CancellationToken.None).ConfigureAwait(false);

        string summary = status == "success"
            ? BuildSummary(output.ToString())
            : errorMessage ?? "Execution failed.";

        return await this.RecordResultAsync(schedule.Id, status, summary, CancellationToken.None).ConfigureAwait(false);
    }

    private Task<ScheduleRunRecord> RecordResultAsync(string scheduleId, string status, string summary, CancellationToken ct)
    {
        ScheduleRunRecord run = new($"run-{Guid.CreateVersion7():N}", scheduleId, status, summary, DateTimeOffset.UtcNow);
        return schedules.RecordScheduleRunAsync(run, summary, run.ExecutedAt, ct);
    }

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
