// Copyright (c) ShuaiHua Du. All rights reserved.

using System.Runtime.CompilerServices;
using System.Text;
using System.Text.Json;
using PeonyAI.Abstractions.Agents;
using PeonyAI.Abstractions.Processes;

namespace PeonyAI.ClaudeCode;

/// <summary>
/// Anthropic Claude Code 本机智能体运行时适配器，通过 `claude -p --output-format stream-json` 对接流式事件。
/// </summary>
public sealed class ClaudeCodeAgentAdapter : IAgentAdapter
{
    private static readonly AgentDescriptor descriptorInstance = new(
        "claude-code",
        "Claude Code",
        "Anthropic Claude Code 本机运行时",
        AgentKind.External,
        "#c26d43",
        new AgentCapabilities(true, true, true, false));

    /// <inheritdoc />
    public AgentDescriptor Descriptor => descriptorInstance;

    /// <inheritdoc />
    public Task<AgentAvailability> CheckAvailabilityAsync(CancellationToken cancellationToken = default)
    {
        return ExternalCliProcessRunner.ProbeAsync(
            "claude",
            "--version",
            "Install Claude Code CLI (`claude`) to enable this runtime.",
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
            yield return new RunFailedEvent("runtime_unavailable", availability.Message ?? "Claude Code CLI is not installed.");
            yield break;
        }

        IReadOnlyList<string> args = BuildArguments(request);

        yield return new StepUpdatedEvent("claude-start", "已启动本机 Claude Code", $"Working directory: {request.FolderPath}", true);

        StringBuilder stderr = new();
        bool emittedTerminal = false;

        await foreach (string line in ExternalCliProcessRunner.StreamLinesAsync(
            "claude",
            args,
            request.FolderPath,
            stderr,
            request.EnvironmentVariables,
            cancellationToken).ConfigureAwait(false))
        {
            foreach (AgentRunEvent mapped in ParseStreamJsonLine(line))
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
                yield return new RunFailedEvent("claude_cli_error", stderr.ToString().Trim());
            }
            else
            {
                yield return new RunCompletedEvent("Completed");
            }
        }
    }

    /// <summary>
    /// 构造调用本机 `claude` CLI 的命令行参数列表。
    /// </summary>
    /// <param name="request">任务执行请求。</param>
    /// <returns>命令行参数列表。</returns>
    public static IReadOnlyList<string> BuildArguments(AgentRunRequest request)
    {
        ArgumentNullException.ThrowIfNull(request);

        List<string> args = ["-p", request.Prompt, "--verbose", "--output-format", "stream-json"];
        if (!string.IsNullOrWhiteSpace(request.ModelId))
        {
            args.Add("--model");
            args.Add(request.ModelId.Trim());
        }

        if (!string.IsNullOrWhiteSpace(request.ExternalSessionId))
        {
            args.Add("--resume");
            args.Add(request.ExternalSessionId);
        }

        if (request.ExecutionMode == ExecutionMode.PlanOnly)
        {
            args.Add("--permission-mode");
            args.Add("plan");
        }

        return args;
    }

    /// <summary>
    /// 解析 Claude Code `--output-format stream-json` 输出的单行 JSON 帧并映射为统一事件。
    /// </summary>
    /// <param name="line">标准输出单行文本。</param>
    /// <returns>映射后的事件集合。</returns>
    public static IReadOnlyList<AgentRunEvent> ParseStreamJsonLine(string line)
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

            if (root.TryGetProperty("session_id", out JsonElement sessionProp))
            {
                string? sessionId = sessionProp.GetString();
                if (!string.IsNullOrWhiteSpace(sessionId))
                {
                    events.Add(new SessionBoundEvent(sessionId));
                }
            }

            string? type = root.TryGetProperty("type", out JsonElement typeProp) ? typeProp.GetString() : null;
            if (string.Equals(type, "assistant", StringComparison.Ordinal)
                && root.TryGetProperty("message", out JsonElement messageProp)
                && messageProp.TryGetProperty("content", out JsonElement contentArray)
                && contentArray.ValueKind == JsonValueKind.Array)
            {
                foreach (JsonElement block in contentArray.EnumerateArray())
                {
                    string? blockType = block.TryGetProperty("type", out JsonElement bt) ? bt.GetString() : null;
                    if (string.Equals(blockType, "text", StringComparison.Ordinal)
                        && block.TryGetProperty("text", out JsonElement textProp))
                    {
                        string? text = textProp.GetString();
                        if (!string.IsNullOrEmpty(text))
                        {
                            events.Add(new TextDeltaEvent(text));
                        }
                    }
                    else if (string.Equals(blockType, "tool_use", StringComparison.Ordinal))
                    {
                        string toolName = block.TryGetProperty("name", out JsonElement nameProp) ? nameProp.GetString() ?? "tool" : "tool";
                        events.Add(new StepUpdatedEvent($"tool-{toolName}", $"调用工具：{toolName}", null, true));
                    }
                }
            }
            else if (string.Equals(type, "result", StringComparison.Ordinal))
            {
                bool isError = root.TryGetProperty("is_error", out JsonElement errProp) && errProp.GetBoolean();
                string? resultText = root.TryGetProperty("result", out JsonElement resProp) ? resProp.GetString() : null;
                events.Add(isError
                    ? new RunFailedEvent("claude_result_error", resultText ?? "Claude Code execution failed.")
                    : new RunCompletedEvent(resultText ?? "Completed"));
            }
        }
        catch (JsonException)
        {
            events.Add(new TextDeltaEvent(line + "\n"));
        }

        return events;
    }
}
