// Copyright (c) ShuaiHua Du. All rights reserved.

namespace PeonyAI;

/// <summary>
/// 执行已配置的 Peony Agent，并转换 Microsoft Agent Framework（MAF）事件。
/// </summary>
/// <param name="store">工作空间持久化契约。</param>
/// <param name="chatClientFactory">多模型 Provider 客户端工厂。</param>
/// <param name="fileGuard">文件夹边界保护与备份服务。</param>
/// <param name="approvalBroker">人机确认审批代理。</param>
/// <param name="skillScanner">本机多路径技能扫描器。</param>
/// <param name="timeProvider">可选时钟提供器；为空时使用系统时钟。</param>
/// <param name="agentName">执行实例的智能体名称。</param>
/// <param name="instructions">执行实例的系统指令。</param>
/// <param name="skillIds">执行实例允许使用的技能标识。</param>
/// <param name="mcpTools">MCP 工具装配服务。</param>
public sealed class PeonyAgentAdapter(
    IModelProviderRepository store,
    ChatClientFactory chatClientFactory,
    IWorkspaceFileGuard fileGuard,
    IApprovalBroker approvalBroker,
    SkillDirectoryScanner skillScanner,
    TimeProvider? timeProvider = null,
    string? agentName = null,
    string? instructions = null,
    IReadOnlyList<string>? skillIds = null,
    PeonyMcpTools? mcpTools = null) : IAgentAdapter
{
    private const int MaxContextFileBytes = 32 * 1024;
    private readonly TimeProvider _timeProvider = timeProvider ?? TimeProvider.System;
    private readonly string _agentName = agentName ?? descriptorInstance.DisplayName;
    private readonly string _instructions = instructions ?? string.Empty;
    private readonly IReadOnlyList<string>? _skillIds = skillIds?.ToArray();

    private static readonly AgentDescriptor descriptorInstance = new(
        "peony",
        "Peony",
        "默认内置智能体，基于 Microsoft Agent Framework 实现",
        AgentOrigin.Builtin,
        "#5a45c6",
        new AgentCapabilities(true, true, true, true));

    /// <inheritdoc />
    public AgentDescriptor Descriptor => descriptorInstance;

    /// <inheritdoc />
    public Task<AgentAvailability> CheckAvailabilityAsync(CancellationToken cancellationToken = default)
    {
        return Task.FromResult(new AgentAvailability(true, typeof(HarnessAgent).Assembly.GetName().Version?.ToString(), "Ready"));
    }

    /// <inheritdoc />
    public IAsyncEnumerable<AgentRunEvent> RunAsync(AgentRunRequest request, CancellationToken cancellationToken = default) =>
        this.RunWorkspaceAsync(request, [], cancellationToken);

    internal async IAsyncEnumerable<AgentRunEvent> RunWorkspaceAsync(
        AgentRunRequest request, IReadOnlyList<ChatMessage> conversation,
        [EnumeratorCancellation] CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(request);
        cancellationToken.ThrowIfCancellationRequested();

        IReadOnlyList<ModelProviderConfig> providers = await store.ListModelProvidersAsync(cancellationToken).ConfigureAwait(false);
        ModelProviderConfig? provider = ResolveProvider(providers, request.ModelProviderId);
        if (provider is null)
        {
            yield return new RunFailedEvent(
                "model_provider_missing",
                "No enabled model provider is configured. Please add an OpenAI, Claude Messages, or compatible provider in Settings.");
            yield break;
        }

        string agentName = this._agentName;
        string modelId = string.IsNullOrWhiteSpace(request.ModelId) ? provider.DefaultModel : request.ModelId.Trim();

        yield return new StepUpdatedEvent(
            "peony-prepare",
            $"{agentName}（{provider.Name} · {modelId}）",
            $"Folder: {request.FolderPath}",
            true);

        IChatClient? providerClient = this.TryCreateClient(provider, modelId, out string? clientError);
        if (providerClient is null)
        {
            yield return new RunFailedEvent("model_client_error", clientError ?? "Failed to create model client.");
            yield break;
        }

        using RunUsageChatClient chatClient = new(providerClient, modelId);
        IReadOnlyList<SkillDescriptor> activeSkills = await this.LoadActiveSkillsAsync(cancellationToken).ConfigureAwait(false);
        string instructions = this.BuildInstructions(request, activeSkills);
        string userPrompt = await BuildPromptWithContextFilesAsync(request, cancellationToken).ConfigureAwait(false);

        Channel<AgentRunEvent> eventChannel = Channel.CreateUnbounded<AgentRunEvent>();
        PeonyFolderTools folderTools = new(request, fileGuard, approvalBroker, evt => eventChannel.Writer.TryWrite(evt));
        IList<AITool> tools = folderTools.CreateTools();
        tools.Add(new PeonyRunTodoTool(evt => eventChannel.Writer.TryWrite(evt)).Create());
        using CancellationTokenSource runCancellation = CancellationTokenSource.CreateLinkedTokenSource(cancellationToken);
        CancellationToken runToken = runCancellation.Token;

        Task runTask = Task.Run(
            async () =>
            {
                try
                {
                    await using PeonyMcpToolSession mcpSession = new();
                    if (mcpTools is not null)
                    {
                        await mcpTools.AddToolsAsync(request, tools, mcpSession, evt => eventChannel.Writer.TryWrite(evt), runToken).ConfigureAwait(false);
                    }

                    HarnessAgent mafAgent = new(chatClient, new HarnessAgentOptions
                    {
                        Name = agentName,
                        ChatOptions = new ChatOptions { Instructions = instructions, Tools = tools },
                        DisableFileMemory = true,
                        DisableWebSearch = true,
                        DisableAgentModeProvider = true,
                        DisableAgentSkillsProvider = true,
                    });
                    IEnumerable<ChatMessage> messages = conversation.Append(new ChatMessage(ChatRole.User, userPrompt));
                    await foreach (AgentResponseUpdate update in mafAgent.RunStreamingAsync(messages, cancellationToken: runToken).ConfigureAwait(false))
                    {
                        if (!string.IsNullOrEmpty(update.Text))
                        {
                            eventChannel.Writer.TryWrite(new TextDeltaEvent(update.Text));
                        }
                    }

                    eventChannel.Writer.TryWrite(chatClient.Complete());
                }
                catch (OperationCanceledException) when (runToken.IsCancellationRequested)
                {
                    eventChannel.Writer.TryWrite(new RunFailedEvent("cancelled", "Task execution was cancelled."));
                }
                catch (OperationCanceledException)
                {
                    eventChannel.Writer.TryWrite(new RunFailedEvent("dependency_interrupted", "An agent dependency interrupted the operation."));
                }
                catch (Exception ex)
                {
                    eventChannel.Writer.TryWrite(new RunFailedEvent("agent_execution_error", ex.Message));
                }
                finally
                {
                    eventChannel.Writer.TryComplete();
                }
            },
            CancellationToken.None);

        try
        {
            await foreach (AgentRunEvent evt in eventChannel.Reader.ReadAllAsync(cancellationToken).ConfigureAwait(false))
            {
                yield return evt;
            }
        }
        finally
        {
            if (!runTask.IsCompleted)
            {
                await runCancellation.CancelAsync().ConfigureAwait(false);
            }

            await runTask.ConfigureAwait(false);
        }
    }

    internal async IAsyncEnumerable<AgentRunEvent> RunTextAsync(
        string? providerId, string? requestedModel, IReadOnlyList<ChatMessage> conversation,
        [EnumeratorCancellation] CancellationToken cancellationToken = default)
    {
        IReadOnlyList<ModelProviderConfig> providers = await store.ListModelProvidersAsync(cancellationToken).ConfigureAwait(false);
        ModelProviderConfig? provider = ResolveProvider(providers, providerId);
        if (provider is null)
        {
            yield return new RunFailedEvent("model_provider_missing", "No enabled model provider is configured.");
            yield break;
        }

        string modelId = string.IsNullOrWhiteSpace(requestedModel) ? provider.DefaultModel : requestedModel.Trim();
        IChatClient? providerClient = this.TryCreateClient(provider, modelId, out string? clientError);
        if (providerClient is null)
        {
            yield return new RunFailedEvent("model_client_error", clientError ?? "Failed to create model client.");
            yield break;
        }

        using RunUsageChatClient client = new(providerClient, modelId);
        ChatOptions options = new() { Instructions = this._instructions };
        bool hasText = false;
        await foreach (ChatResponseUpdate update in client.GetStreamingResponseAsync(conversation, options, cancellationToken).ConfigureAwait(false))
        {
            string? text = update.Text;
            if (!string.IsNullOrEmpty(text))
            {
                hasText |= !string.IsNullOrWhiteSpace(text);
                yield return new TextDeltaEvent(text);
            }
        }

        yield return hasText
            ? client.Complete()
            : new RunFailedEvent("empty_response", "The model returned no text.");
    }

    private async Task<IReadOnlyList<SkillDescriptor>> LoadActiveSkillsAsync(
        CancellationToken cancellationToken)
    {
        IReadOnlyList<SkillDescriptor> all = await skillScanner.ScanAsync(cancellationToken).ConfigureAwait(false);
        IEnumerable<SkillDescriptor> enabled = all.Where(static s => s.Enabled);
        if (this._skillIds is { Count: > 0 } allowedIds)
        {
            HashSet<string> allowed = new(allowedIds, StringComparer.OrdinalIgnoreCase);
            enabled = enabled.Where(s => allowed.Contains(s.Id));
        }

        return enabled.Take(20).ToList();
    }

    private IChatClient? TryCreateClient(ModelProviderConfig provider, string modelId, out string? errorMessage)
    {
        try
        {
            errorMessage = null;
            return chatClientFactory.CreateClient(provider, modelId);
        }
        catch (Exception ex)
        {
            errorMessage = ex.Message;
            return null;
        }
    }

    private static ModelProviderConfig? ResolveProvider(IReadOnlyList<ModelProviderConfig> providers, string? requestedProviderId)
    {
        if (!string.IsNullOrWhiteSpace(requestedProviderId))
        {
            ModelProviderConfig? exact = providers.FirstOrDefault(p =>
                p.Enabled && string.Equals(p.Id, requestedProviderId, StringComparison.OrdinalIgnoreCase));
            if (exact is not null)
            {
                return exact;
            }
        }

        return providers.FirstOrDefault(static p => p.Enabled);
    }

    private string BuildInstructions(AgentRunRequest request, IReadOnlyList<SkillDescriptor> activeSkills)
    {
        StringBuilder builder = new();
        builder.AppendLine(this._instructions);
        builder.AppendLine($"Current local time: {TimeZoneResolver.FormatLocalTimeContext(this._timeProvider.GetUtcNow())}");
        builder.AppendLine($"Current working folder: {request.FolderPath}");
        builder.AppendLine($"Execution mode: {request.ExecutionMode}");

        if (!string.IsNullOrWhiteSpace(request.ProfileContext))
        {
            builder.AppendLine($"User profile and preferences: {request.ProfileContext}");
        }

        if (activeSkills.Count > 0)
        {
            builder.AppendLine("Available local skills:");
            foreach (SkillDescriptor skill in activeSkills)
            {
                builder.AppendLine($"- {skill.Name}: {skill.Description}");
            }
        }

        return builder.ToString().Trim();
    }

    private static async Task<string> BuildPromptWithContextFilesAsync(AgentRunRequest request, CancellationToken cancellationToken)
    {
        if (request.ContextFiles is null || request.ContextFiles.Count == 0)
        {
            return request.Prompt;
        }

        StringBuilder builder = new();
        builder.AppendLine("Referenced files from the current folder:");
        foreach (string relativePath in request.ContextFiles)
        {
            try
            {
                string safePath = FileGuardService.ResolveSafePath(request.FolderPath, relativePath);
                if (!File.Exists(safePath))
                {
                    continue;
                }

                FileInfo info = new(safePath);
                if (info.Length > MaxContextFileBytes)
                {
                    builder.AppendLine($"- {relativePath} (omitted: file size {info.Length} bytes exceeds inline preview limit)");
                    continue;
                }

                string content = await File.ReadAllTextAsync(safePath, cancellationToken).ConfigureAwait(false);
                builder.AppendLine($"--- {relativePath} ---");
                builder.AppendLine(content);
            }
            catch (UnauthorizedAccessException)
            {
                // Ignore any out-of-bounds context path.
            }
        }

        builder.AppendLine();
        builder.AppendLine("User request:");
        builder.Append(request.Prompt);
        return builder.ToString();
    }
}
