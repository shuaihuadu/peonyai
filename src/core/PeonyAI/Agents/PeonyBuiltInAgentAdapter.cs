// Copyright (c) ShuaiHua Du. All rights reserved.

using System.Runtime.CompilerServices;
using System.Text;
using Microsoft.Agents.AI;
using Microsoft.Extensions.AI;
using PeonyAI.Abstractions.Agents;
using PeonyAI.Abstractions.Models;
using PeonyAI.Models;
using PeonyAI.Storage;
using PeonyAI.Tools;

namespace PeonyAI.Agents;

/// <summary>
/// 基于 Microsoft Agent Framework（MAF）的默认内置 Peony Agent 适配器，同时承载用户在应用内设计的自定义 Agent。
/// </summary>
/// <param name="store">本地 SQLite 存储。</param>
/// <param name="chatClientFactory">多模型 Provider 客户端工厂。</param>
public sealed class PeonyBuiltInAgentAdapter(
    PeonySqliteStore store,
    ChatClientFactory chatClientFactory) : IAgentAdapter
{
    private const int MaxContextFileBytes = 32 * 1024;

    private static readonly AgentDescriptor descriptorInstance = new(
        "peony",
        "Peony",
        "默认内置智能体，基于 Microsoft Agent Framework 实现",
        AgentKind.Builtin,
        "#5a45c6",
        new AgentCapabilities(true, true, true, true));

    /// <inheritdoc />
    public AgentDescriptor Descriptor => descriptorInstance;

    /// <inheritdoc />
    public Task<AgentAvailability> CheckAvailabilityAsync(CancellationToken cancellationToken = default)
    {
        return Task.FromResult(new AgentAvailability(true, "MAF 1.15", "Ready"));
    }

    /// <inheritdoc />
    public async IAsyncEnumerable<AgentRunEvent> RunAsync(
        AgentRunRequest request,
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

        string agentName = request.CustomAgent?.Name ?? this.Descriptor.DisplayName;
        string modelId = string.IsNullOrWhiteSpace(request.ModelId) ? provider.DefaultModel : request.ModelId.Trim();

        yield return new StepUpdatedEvent(
            "peony-prepare",
            $"已准备 {agentName}（{provider.Name} · {modelId}）",
            $"Folder: {request.FolderPath}",
            true);

        using IChatClient? chatClient = this.TryCreateClient(provider, modelId, out string? clientError);
        if (chatClient is null)
        {
            yield return new RunFailedEvent("model_client_error", clientError ?? "Failed to create model client.");
            yield break;
        }

        string instructions = BuildInstructions(request);
        string userPrompt = await BuildPromptWithContextFilesAsync(request, cancellationToken).ConfigureAwait(false);

        ChatClientAgent mafAgent = new(chatClient, instructions: instructions, name: agentName);

        await foreach (AgentResponseUpdate update in mafAgent.RunStreamingAsync(userPrompt, cancellationToken: cancellationToken).ConfigureAwait(false))
        {
            if (!string.IsNullOrEmpty(update.Text))
            {
                yield return new TextDeltaEvent(update.Text);
            }
        }

        yield return new RunCompletedEvent("Completed");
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

    private static string BuildInstructions(AgentRunRequest request)
    {
        StringBuilder builder = new();
        builder.AppendLine("You are Peony, a helpful desktop AI agent assisting the user with files, documents, spreadsheets, scripts, and research.");
        builder.AppendLine($"Current working folder: {request.FolderPath}");
        builder.AppendLine($"Execution mode: {request.ExecutionMode}");

        if (!string.IsNullOrWhiteSpace(request.ProfileContext))
        {
            builder.AppendLine($"User profile and preferences: {request.ProfileContext}");
        }

        if (!string.IsNullOrWhiteSpace(request.CustomAgent?.Instructions))
        {
            builder.AppendLine("Custom agent instructions:");
            builder.AppendLine(request.CustomAgent.Instructions);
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
