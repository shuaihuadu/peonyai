// Copyright (c) ShuaiHua Du. All rights reserved.

namespace PeonyAI;

/// <summary>
/// 为内置 Peony Agent 提供受控的文件夹读写工具集，统一经过路径边界校验、协作模式审批与文件自动备份。
/// </summary>
/// <param name="request">当前任务执行请求。</param>
/// <param name="fileGuard">文件边界保护与备份服务。</param>
/// <param name="approvalBroker">人机确认审批代理。</param>
/// <param name="emitEvent">向任务事件流发射事件的回调。</param>
/// <param name="approvalPolicy">可选的审批决策策略。</param>
public sealed class PeonyFolderTools(
    AgentRunRequest request,
    IWorkspaceFileGuard fileGuard,
    IApprovalBroker approvalBroker,
    Action<AgentRunEvent> emitEvent,
    IApprovalPolicy? approvalPolicy = null)
{
    private const int MaxReadBytes = 64 * 1024;
    private readonly IApprovalPolicy _approvalPolicy = approvalPolicy ?? new DefaultApprovalPolicy(approvalBroker);
    private bool _sessionWriteApproved = request.ExecutionMode == AgentExecutionMode.AutoHandle;

    /// <summary>
    /// 构造供 Microsoft Agent Framework 使用的工具列表。
    /// </summary>
    /// <returns>包含列目录、读文件、写文件与删除文件的工具集合。</returns>
    public IList<AITool> CreateTools()
    {
        return
        [
            AIFunctionFactory.Create(this.ListFolderFiles, "list_folder_files", "List files and subdirectories inside the bound working folder."),
            AIFunctionFactory.Create(this.ReadTextFileAsync, "read_text_file", "Read a UTF-8 text file inside the bound working folder."),
            AIFunctionFactory.Create(this.WriteTextFileAsync, "write_text_file", "Create or overwrite a text file inside the bound working folder with automatic backup."),
            AIFunctionFactory.Create(this.DeleteFileAsync, "delete_file", "Delete a file inside the bound working folder with automatic backup."),
        ];
    }

    [Description("List files and subdirectories inside the bound working folder.")]
    private string ListFolderFiles([Description("Optional relative subdirectory path.")] string? subPath = null)
    {
        string targetDir = string.IsNullOrWhiteSpace(subPath)
            ? Path.GetFullPath(request.FolderPath)
            : fileGuard.ResolveSafePath(request.FolderPath, subPath);

        if (!Directory.Exists(targetDir))
        {
            return $"Directory not found: {subPath ?? "."}";
        }

        List<string> entries = [];
        foreach (string dir in Directory.EnumerateDirectories(targetDir).OrderBy(static d => d, StringComparer.OrdinalIgnoreCase).Take(100))
        {
            entries.Add($"[dir] {Path.GetFileName(dir)}");
        }

        foreach (string file in Directory.EnumerateFiles(targetDir).OrderBy(static f => f, StringComparer.OrdinalIgnoreCase).Take(200))
        {
            entries.Add(Path.GetFileName(file));
        }

        emitEvent(new StepUpdatedEvent(
            $"list-{Guid.CreateVersion7():N}",
            $"已查看文件夹目录（共 {entries.Count} 项）",
            subPath ?? ".",
            true)
        { ToolStatus = "completed" });

        return entries.Count == 0 ? "(empty directory)" : string.Join("\n", entries);
    }

    [Description("Read a UTF-8 text file inside the bound working folder.")]
    private async Task<string> ReadTextFileAsync(
        [Description("Relative path of the file inside the bound folder.")] string relativePath,
        CancellationToken cancellationToken = default)
    {
        string safePath = fileGuard.ResolveSafePath(request.FolderPath, relativePath);
        if (!File.Exists(safePath))
        {
            return $"File not found: {relativePath}";
        }

        FileInfo info = new(safePath);
        if (info.Length > MaxReadBytes)
        {
            byte[] buffer = new byte[MaxReadBytes];
            await using FileStream stream = File.OpenRead(safePath);
            int read = await stream.ReadAsync(buffer.AsMemory(0, MaxReadBytes), cancellationToken).ConfigureAwait(false);
            string partial = Encoding.UTF8.GetString(buffer, 0, read);
            emitEvent(new StepUpdatedEvent($"read-{Guid.CreateVersion7():N}", $"已读取文件前 64KB：{relativePath}", null, true) { ToolStatus = "completed" });
            return partial + "\n...(truncated)";
        }

        string content = await File.ReadAllTextAsync(safePath, cancellationToken).ConfigureAwait(false);
        emitEvent(new StepUpdatedEvent($"read-{Guid.CreateVersion7():N}", $"已读取文件：{relativePath}", null, true) { ToolStatus = "completed" });
        return content;
    }

    [Description("Create or overwrite a text file inside the bound working folder with automatic backup.")]
    private async Task<string> WriteTextFileAsync(
        [Description("Relative path of the file to write.")] string relativePath,
        [Description("Full text content to write into the file.")] string content,
        CancellationToken cancellationToken = default)
    {
        string? deniedReason = await this.EnsureWriteAllowedAsync(
            $"需要确认：写入文件「{relativePath}」",
            "将内容写入当前绑定文件夹中的目标文件，写入前会自动备份原文件以便一键恢复。",
            $"write_text_file -> {relativePath} ({content.Length} chars)",
            cancellationToken).ConfigureAwait(false);
        if (deniedReason is not null)
        {
            return deniedReason;
        }

        FileChangeRecord change = await fileGuard.WriteTextFileAsync(
            request.TaskId,
            request.FolderPath,
            relativePath,
            content,
            cancellationToken).ConfigureAwait(false);

        emitEvent(new FileChangedEvent(change));
        emitEvent(new ArtifactProducedEvent(new ArtifactInfo(
            $"art-{change.Id:N}",
            Path.GetFileName(relativePath),
            change.RelativePath,
            InferArtifactType(relativePath))));
        emitEvent(new StepUpdatedEvent(
            $"write-{change.Id:N}",
            $"已写入文件：{change.RelativePath}",
            change.ChangeType == FileChangeType.Added ? "Created new file" : "Updated file (backup saved)",
            true)
        { ToolStatus = "completed" });

        return $"Successfully wrote {change.RelativePath}.";
    }

    [Description("Delete a file inside the bound working folder with automatic backup.")]
    private async Task<string> DeleteFileAsync(
        [Description("Relative path of the file to delete.")] string relativePath,
        CancellationToken cancellationToken = default)
    {
        string? deniedReason = await this.EnsureWriteAllowedAsync(
            $"需要确认：删除文件「{relativePath}」",
            "将删除当前绑定文件夹中的目标文件，删除前会自动留存备份快照以便随时恢复。",
            $"delete_file -> {relativePath}",
            cancellationToken).ConfigureAwait(false);
        if (deniedReason is not null)
        {
            return deniedReason;
        }

        FileChangeRecord change = await fileGuard.DeleteFileAsync(
            request.TaskId,
            request.FolderPath,
            relativePath,
            cancellationToken).ConfigureAwait(false);

        emitEvent(new FileChangedEvent(change));
        emitEvent(new StepUpdatedEvent(
            $"delete-{change.Id:N}",
            $"已删除文件：{change.RelativePath}",
            "Original file backed up for restore",
            true)
        { ToolStatus = "completed" });

        return $"Successfully deleted {change.RelativePath}.";
    }

    private async Task<string?> EnsureWriteAllowedAsync(
        string title,
        string description,
        string preview,
        CancellationToken cancellationToken)
    {
        if (request.ExecutionMode == AgentExecutionMode.PlanOnly)
        {
            return "Operation denied: current task is in PlanOnly mode (read-only).";
        }

        if (this._sessionWriteApproved)
        {
            return null;
        }

        ApprovalRequest approvalRequest = new(Guid.CreateVersion7(), request.TaskId, title, description, preview);
        ApprovalDecision decision = await this._approvalPolicy.EvaluateAsync(
            request.ExecutionMode,
            approvalRequest,
            req => emitEvent(new ApprovalRequiredEvent(req.ApprovalId, req.Title, req.Description, req.Preview)),
            cancellationToken).ConfigureAwait(false);

        if (decision.Action == ApprovalAction.Deny)
        {
            return "Operation cancelled by user.";
        }

        if (decision.Action == ApprovalAction.AllowSession)
        {
            this._sessionWriteApproved = true;
        }

        return null;
    }

    private static ArtifactType InferArtifactType(string relativePath)
    {
        string ext = Path.GetExtension(relativePath);
        if (ext.Equals(".md", StringComparison.OrdinalIgnoreCase) || ext.Equals(".markdown", StringComparison.OrdinalIgnoreCase))
        {
            return ArtifactType.Markdown;
        }

        if (ext.Equals(".csv", StringComparison.OrdinalIgnoreCase) || ext.Equals(".xlsx", StringComparison.OrdinalIgnoreCase))
        {
            return ArtifactType.Table;
        }

        return ArtifactType.File;
    }
}
