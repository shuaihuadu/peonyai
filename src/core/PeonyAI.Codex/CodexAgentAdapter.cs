// Copyright (c) ShuaiHua Du. All rights reserved.

using System.Runtime.CompilerServices;
using System.Text;
using System.Text.Json;
using PeonyAI.Abstractions.Agents;
using PeonyAI.Abstractions.Processes;

namespace PeonyAI.Codex;

/// <summary>
/// OpenAI Codex 本机智能体运行时适配器，通过 `codex exec --json` 对接结构化 JSONL 事件流。
/// </summary>
public sealed class CodexAgentAdapter : IAgentAdapter
{
    private static readonly AgentDescriptor descriptorInstance = new(
        "codex",
        "Codex",
        "OpenAI Codex 本机运行时",
        AgentKind.External,
        "#2563eb",
        new AgentCapabilities(true, true, true, false));

    /// <inheritdoc />
    public AgentDescriptor Descriptor => descriptorInstance;

    /// <inheritdoc />
    public Task<AgentAvailability> CheckAvailabilityAsync(CancellationToken cancellationToken = default)
    {
        return ExternalCliProcessRunner.ProbeAsync(
            "codex",
            "--version",
            "Install OpenAI Codex CLI (`codex`) to enable this runtime.",
            cancellationToken);
    }

    /// <inheritdoc />
    public async IAsyncEnumerable<AgentRunEvent> RunAsync(
        AgentRunRequest request,
        [EnumeratorCancellation] CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(request);
        AgentAvailability availability = await this.CheckAvailabilityAsync(cancellationToken).ConfigureAwait(false);
        if (!availability.IsAvailable)
        {
            yield return new RunFailedEvent("runtime_unavailable", availability.Message ?? "Codex CLI is not installed.");
            yield break;
        }

        List<string> args = ["exec", "--json", "--skip-git-repo-check"];
        if (request.ExecutionMode == ExecutionMode.PlanOnly)
        {
            args.Add("--sandbox");
            args.Add("read-only");
        }

        args.Add(request.Prompt);

        yield return new StepUpdatedEvent("codex-start", "已启动本机 Codex", $"Working directory: {request.FolderPath}", true);

        StringBuilder stderr = new();
        bool emittedTerminal = false;

        await foreach (string line in ExternalCliProcessRunner.StreamLinesAsync("codex", args, request.FolderPath, stderr, cancellationToken).ConfigureAwait(false))
        {
            foreach (AgentRunEvent mapped in ParseJsonlLine(line))
            {
                if (mapped is RunCompletedEvent or RunFailedEvent)
                {
                    emittedTerminal = true;
                }

                yield return mapped;
            }
        }

        if (!emittedTerminal)
        {
            if (stderr.Length > 0)
            {
                yield return new RunFailedEvent("codex_cli_error", stderr.ToString().Trim());
            }
            else
            {
                yield return new RunCompletedEvent("Completed");
            }
        }
    }

    /// <summary>
    /// 解析 Codex `exec --json` 输出的单行 JSONL 事件并映射为统一事件。
    /// </summary>
    /// <param name="line">标准输出单行文本。</param>
    /// <returns>映射后的事件集合。</returns>
    public static IReadOnlyList<AgentRunEvent> ParseJsonlLine(string line)
    {
        if (string.IsNullOrWhiteSpace(line))
        {
            return [];
        }

        List<AgentRunEvent> events = [];
        try
        {
            using JsonDocument doc = JsonDocument.Parse(line);
            JsonElement root = doc.RootElement;
            string? type = root.TryGetProperty("type", out JsonElement typeProp) ? typeProp.GetString() : null;

            if (string.Equals(type, "thread.started", StringComparison.Ordinal)
                && root.TryGetProperty("thread_id", out JsonElement threadProp))
            {
                string? threadId = threadProp.GetString();
                if (!string.IsNullOrWhiteSpace(threadId))
                {
                    events.Add(new SessionBoundEvent(threadId));
                }
            }
            else if (string.Equals(type, "item.completed", StringComparison.Ordinal)
                && root.TryGetProperty("item", out JsonElement itemProp))
            {
                string? itemType = itemProp.TryGetProperty("type", out JsonElement it) ? it.GetString() : null;
                if (string.Equals(itemType, "agent_message", StringComparison.Ordinal)
                    && itemProp.TryGetProperty("text", out JsonElement textProp))
                {
                    string? text = textProp.GetString();
                    if (!string.IsNullOrEmpty(text))
                    {
                        events.Add(new TextDeltaEvent(text));
                    }
                }
                else if (string.Equals(itemType, "command_execution", StringComparison.Ordinal))
                {
                    string cmd = itemProp.TryGetProperty("command", out JsonElement cmdProp) ? cmdProp.GetString() ?? "command" : "command";
                    events.Add(new StepUpdatedEvent("codex-cmd", $"已执行命令：{cmd}", null, true));
                }
            }
            else if (string.Equals(type, "turn.completed", StringComparison.Ordinal))
            {
                events.Add(new RunCompletedEvent("Completed"));
            }
            else if (string.Equals(type, "error", StringComparison.Ordinal))
            {
                string msg = root.TryGetProperty("message", out JsonElement msgProp) ? msgProp.GetString() ?? "Codex error." : "Codex error.";
                events.Add(new RunFailedEvent("codex_error", msg));
            }
        }
        catch (JsonException)
        {
            events.Add(new TextDeltaEvent(line + "\n"));
        }

        return events;
    }
}
