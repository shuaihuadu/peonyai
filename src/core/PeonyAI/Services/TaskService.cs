// Copyright (c) ShuaiHua Du. All rights reserved.

namespace PeonyAI;

/// <summary>任务执行、上下文编排和文件恢复服务。</summary>
/// <param name="tasks">任务仓储。</param>
/// <param name="folders">文件夹仓储。</param>
/// <param name="profileRepository">用户身份仓储。</param>
/// <param name="agentResolver">业务智能体解析服务。</param>
/// <param name="changes">文件变更仓储。</param>
/// <param name="coordinator">任务执行协调器。</param>
/// <param name="fileGuard">文件恢复服务。</param>
public sealed class TaskService(ITaskRepository tasks, IFolderRepository folders, IProfileRepository profileRepository, AgentResolver agentResolver, IFileChangeRepository changes, TaskExecutionCoordinator coordinator, IWorkspaceFileGuard fileGuard)
{
    /// <inheritdoc cref="ITaskRepository.ListTasksAsync" />
    public Task<IReadOnlyList<TaskRecord>> ListAsync(CancellationToken ct) => tasks.ListTasksAsync(ct);

    /// <inheritdoc cref="ITaskRepository.ListTaskPageAsync" />
    public Task<PagedResult<TaskRecord>> ListPageAsync(int pageNumber, int pageSize, CancellationToken cancellationToken) =>
        tasks.ListTaskPageAsync(pageNumber, pageSize, cancellationToken);

    /// <inheritdoc cref="ITaskRepository.GetTaskAsync" />
    public Task<TaskRecord?> GetAsync(Guid id, CancellationToken ct) => tasks.GetTaskAsync(id, ct);

    /// <summary>创建任务并启动执行。</summary>
    /// <param name="folderId">目录标识。</param>
    /// <param name="prompt">任务需求。</param>
    /// <param name="agentId">智能体标识。</param>
    /// <param name="executionMode">协作模式。</param>
    /// <param name="modelProviderId">模型提供方。</param>
    /// <param name="modelId">模型标识。</param>
    /// <param name="contextFiles">上下文文件。</param>
    /// <param name="ct">取消令牌。</param>
    /// <returns>新任务或缺失资源信息。</returns>
    public async Task<OperationResult<TaskRecord>> CreateAsync(
        Guid folderId, string prompt, string? agentId, AgentExecutionMode executionMode,
        string? modelProviderId, string? modelId, IReadOnlyList<string>? contextFiles, CancellationToken ct)
    {
        FolderInfo? folder = await folders.GetFolderAsync(folderId, ct).ConfigureAwait(false);
        if (folder is null)
        {
            return new(null, PeonyErrors.FolderNotFound, true);
        }

        string selectedAgentId = string.IsNullOrWhiteSpace(agentId) ? "peony-agent" : agentId.Trim();
        string title = prompt.Length > 32 ? prompt[..32] : prompt;
        TaskRecord task = await tasks.CreateTaskAsync(folder.Id, title.Trim(), selectedAgentId, executionMode, "running", ct).ConfigureAwait(false);
        IReadOnlyList<UserProfile> profiles = await profileRepository.ListProfilesAsync(ct).ConfigureAwait(false);
        UserProfile? activeProfile = profiles.FirstOrDefault(static p => p.IsActive) ?? profiles.FirstOrDefault();
        string? profileContext = activeProfile is null
            ? null
            : $"{activeProfile.Name} ({activeProfile.Role}, tone={activeProfile.Tone}): {activeProfile.Bio}";
        (IAgentAdapter? adapter, string? defaultProviderId, string? defaultModelId) = await agentResolver.ResolveAsync(selectedAgentId, ct).ConfigureAwait(false);
        AgentRunRequest runRequest = new(
            task.Id, folder.Path, prompt, executionMode,
            modelProviderId ?? defaultProviderId, modelId ?? defaultModelId,
            profileContext, null, contextFiles);
        coordinator.StartRun(runRequest, adapter, selectedAgentId);
        return new(task);
    }

    /// <summary>使用现有任务会话继续执行。</summary>
    /// <param name="id">任务标识。</param>
    /// <param name="prompt">新需求。</param>
    /// <param name="contextFiles">上下文文件。</param>
    /// <param name="ct">取消令牌。</param>
    /// <returns>任务或缺失资源信息。</returns>
    public async Task<OperationResult<TaskRecord>> SendMessageAsync(Guid id, string prompt, IReadOnlyList<string>? contextFiles, CancellationToken ct)
    {
        TaskRecord? task = await tasks.GetTaskAsync(id, ct).ConfigureAwait(false);
        if (task is null)
        {
            return new(null, IsMissing: true);
        }

        FolderInfo? folder = await folders.GetFolderAsync(task.FolderId, ct).ConfigureAwait(false);
        if (folder is null)
        {
            return new(null, PeonyErrors.FolderNotFound, true);
        }

        (IAgentAdapter? adapter, string? defaultProviderId, string? defaultModelId) = await agentResolver.ResolveAsync(task.AgentId, ct).ConfigureAwait(false);
        AgentRunRequest runRequest = new(task.Id, folder.Path, prompt, task.ExecutionMode,
            ModelProviderId: defaultProviderId, ModelId: defaultModelId,
            ExternalSessionId: task.ExternalSessionId, ContextFiles: contextFiles);
        coordinator.StartRun(runRequest, adapter, task.AgentId);
        return new(task);
    }

    /// <summary>取消运行中的任务。</summary>
    /// <param name="id">任务标识。</param>
    /// <returns>是否成功请求取消。</returns>
    public bool Cancel(Guid id) => coordinator.Cancel(id);

    /// <inheritdoc cref="TaskExecutionCoordinator.SubscribeAsync" />
    public IAsyncEnumerable<TaskEventRecord> SubscribeAsync(Guid id, long afterSeq, CancellationToken ct) => coordinator.SubscribeAsync(id, afterSeq, ct);

    /// <inheritdoc cref="IFileChangeRepository.ListFileChangesAsync" />
    public Task<IReadOnlyList<FileChangeRecord>> ListChangesAsync(Guid id, CancellationToken ct) => changes.ListFileChangesAsync(id, ct);

    /// <summary>恢复任务产生的文件变更。</summary>
    /// <param name="id">任务标识。</param>
    /// <param name="changeId">指定变更，为 null 时恢复全部。</param>
    /// <param name="ct">取消令牌。</param>
    /// <returns>恢复数量或缺失资源信息。</returns>
    public async Task<OperationResult<int>> RestoreAsync(Guid id, Guid? changeId, CancellationToken ct)
    {
        TaskRecord? task = await tasks.GetTaskAsync(id, ct).ConfigureAwait(false);
        if (task is null)
        {
            return new(0, IsMissing: true);
        }

        FolderInfo? folder = await folders.GetFolderAsync(task.FolderId, ct).ConfigureAwait(false);
        if (folder is null)
        {
            return new(0, PeonyErrors.FolderNotFound, true);
        }

        return new(await fileGuard.RestoreAsync(id, folder.Path, changeId, ct).ConfigureAwait(false));
    }
}
