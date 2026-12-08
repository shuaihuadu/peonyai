// Copyright (c) ShuaiHua Du. All rights reserved.

namespace PeonyAI.Storage;

/// <summary>工作空间应用服务使用的持久化契约。</summary>
public interface IWorkspaceStore
{
    /// <summary>获取数据库路径。</summary>
    string DatabasePath { get; }

    /// <inheritdoc cref="PeonySqliteStore.ListProfilesAsync" />
    Task<IReadOnlyList<UserProfile>> ListProfilesAsync(CancellationToken cancellationToken = default);
    /// <inheritdoc cref="PeonySqliteStore.UpsertProfileAsync" />
    Task<UserProfile> UpsertProfileAsync(UserProfile profile, CancellationToken cancellationToken = default);
    /// <inheritdoc cref="PeonySqliteStore.ListModelProvidersAsync" />
    Task<IReadOnlyList<ModelProviderConfig>> ListModelProvidersAsync(CancellationToken cancellationToken = default);
    /// <inheritdoc cref="PeonySqliteStore.UpsertModelProviderAsync" />
    Task<ModelProviderConfig> UpsertModelProviderAsync(ModelProviderConfig config, CancellationToken cancellationToken = default);
    /// <inheritdoc cref="PeonySqliteStore.DeleteModelProviderAsync" />
    Task<bool> DeleteModelProviderAsync(string providerId, CancellationToken cancellationToken = default);
    /// <inheritdoc cref="PeonySqliteStore.ListCustomAgentsAsync" />
    Task<IReadOnlyList<CustomAgentDefinition>> ListCustomAgentsAsync(CancellationToken cancellationToken = default);
    /// <inheritdoc cref="PeonySqliteStore.UpsertCustomAgentAsync" />
    Task<CustomAgentDefinition> UpsertCustomAgentAsync(CustomAgentDefinition definition, CancellationToken cancellationToken = default);
    /// <inheritdoc cref="PeonySqliteStore.DeleteCustomAgentAsync" />
    Task<bool> DeleteCustomAgentAsync(string agentId, CancellationToken cancellationToken = default);
    /// <inheritdoc cref="PeonySqliteStore.ListFoldersAsync" />
    Task<IReadOnlyList<FolderInfo>> ListFoldersAsync(CancellationToken cancellationToken = default);
    /// <inheritdoc cref="PeonySqliteStore.GetFolderAsync" />
    Task<FolderInfo?> GetFolderAsync(Guid folderId, CancellationToken cancellationToken = default);
    /// <inheritdoc cref="PeonySqliteStore.UpsertFolderAsync" />
    Task<FolderInfo> UpsertFolderAsync(string path, string? name = null, CancellationToken cancellationToken = default);
    /// <inheritdoc cref="PeonySqliteStore.DeleteFolderAsync" />
    Task<bool> DeleteFolderAsync(Guid folderId, CancellationToken cancellationToken = default);
    /// <inheritdoc cref="PeonySqliteStore.ListTasksAsync" />
    Task<IReadOnlyList<TaskRecord>> ListTasksAsync(CancellationToken cancellationToken = default);
    /// <inheritdoc cref="PeonySqliteStore.GetTaskAsync" />
    Task<TaskRecord?> GetTaskAsync(Guid taskId, CancellationToken cancellationToken = default);
    /// <inheritdoc cref="PeonySqliteStore.CreateTaskAsync" />
    Task<TaskRecord> CreateTaskAsync(Guid folderId, string title, string agentId, ExecutionMode executionMode, CancellationToken cancellationToken = default);
    /// <inheritdoc cref="PeonySqliteStore.ListFileChangesAsync" />
    Task<IReadOnlyList<FileChangeRecord>> ListFileChangesAsync(Guid taskId, CancellationToken cancellationToken = default);
    /// <inheritdoc cref="PeonySqliteStore.ListSkillPathsAsync" />
    Task<IReadOnlyList<SkillPathRecord>> ListSkillPathsAsync(CancellationToken cancellationToken = default);
    /// <inheritdoc cref="PeonySqliteStore.AddSkillPathAsync" />
    Task<SkillPathRecord> AddSkillPathAsync(string path, CancellationToken cancellationToken = default);
    /// <inheritdoc cref="PeonySqliteStore.SetSkillPathEnabledAsync" />
    Task<bool> SetSkillPathEnabledAsync(string id, bool enabled, CancellationToken cancellationToken = default);
    /// <inheritdoc cref="PeonySqliteStore.DeleteSkillPathAsync" />
    Task<bool> DeleteSkillPathAsync(string id, CancellationToken cancellationToken = default);
    /// <inheritdoc cref="PeonySqliteStore.ListMcpServersAsync" />
    Task<IReadOnlyList<McpServerDefinition>> ListMcpServersAsync(CancellationToken cancellationToken = default);
    /// <inheritdoc cref="PeonySqliteStore.UpsertMcpServerAsync" />
    Task<McpServerDefinition> UpsertMcpServerAsync(McpServerDefinition server, CancellationToken cancellationToken = default);
    /// <inheritdoc cref="PeonySqliteStore.DeleteMcpServerAsync" />
    Task<bool> DeleteMcpServerAsync(string id, CancellationToken cancellationToken = default);
    /// <inheritdoc cref="PeonySqliteStore.ListSchedulesAsync" />
    Task<IReadOnlyList<ScheduleDefinition>> ListSchedulesAsync(CancellationToken cancellationToken = default);
    /// <inheritdoc cref="PeonySqliteStore.UpsertScheduleAsync" />
    Task<ScheduleDefinition> UpsertScheduleAsync(ScheduleDefinition schedule, CancellationToken cancellationToken = default);
    /// <inheritdoc cref="PeonySqliteStore.DeleteScheduleAsync" />
    Task<bool> DeleteScheduleAsync(string id, CancellationToken cancellationToken = default);
    /// <inheritdoc cref="PeonySqliteStore.ListScheduleRunsAsync" />
    Task<IReadOnlyList<ScheduleRunRecord>> ListScheduleRunsAsync(int limit = 50, CancellationToken cancellationToken = default);
    /// <inheritdoc cref="PeonySqliteStore.GetSettingAsync" />
    Task<string?> GetSettingAsync(string key, CancellationToken cancellationToken = default);
    /// <inheritdoc cref="PeonySqliteStore.SetSettingAsync" />
    Task SetSettingAsync(string key, string valueJson, CancellationToken cancellationToken = default);
}
