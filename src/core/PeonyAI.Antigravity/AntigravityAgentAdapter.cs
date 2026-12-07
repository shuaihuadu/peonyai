// Copyright (c) ShuaiHua Du. All rights reserved.

using System.Diagnostics;
using System.Runtime.CompilerServices;
using PeonyAI.Abstractions.Agents;

namespace PeonyAI.Antigravity;

/// <summary>
/// Google Antigravity 本机智能体运行时适配器。
/// </summary>
public sealed class AntigravityAgentAdapter : IAgentAdapter
{
    private static readonly AgentDescriptor descriptorInstance = new(
        "antigravity",
        "Google Antigravity",
        "Google Antigravity 本机运行时",
        AgentKind.External,
        "#0284c7",
        new AgentCapabilities(true, true, true, false));

    /// <inheritdoc />
    public AgentDescriptor Descriptor => descriptorInstance;

    /// <inheritdoc />
    public async Task<AgentAvailability> CheckAvailabilityAsync(CancellationToken cancellationToken = default)
    {
        return await ProbeCliAsync("antigravity", "--version", "Install Google Antigravity CLI (`antigravity`) to enable this runtime.", cancellationToken).ConfigureAwait(false);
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
            yield return new RunFailedEvent("runtime_unavailable", availability.Message ?? "Google Antigravity CLI is not installed.");
            yield break;
        }

        yield return new StepUpdatedEvent("antigravity-init", "已连接本机 Google Antigravity 运行时", $"Working directory: {request.FolderPath}", true);
        yield return new RunFailedEvent("not_implemented", "Google Antigravity protocol bridge will be wired in Phase 4.");
    }

    private static async Task<AgentAvailability> ProbeCliAsync(
        string fileName,
        string arguments,
        string missingMessage,
        CancellationToken cancellationToken)
    {
        try
        {
            ProcessStartInfo startInfo = new()
            {
                FileName = fileName,
                Arguments = arguments,
                RedirectStandardOutput = true,
                RedirectStandardError = true,
                UseShellExecute = false,
                CreateNoWindow = true,
            };

            using Process? process = Process.Start(startInfo);
            if (process is null)
            {
                return new AgentAvailability(false, null, missingMessage);
            }

            string stdout = await process.StandardOutput.ReadToEndAsync(cancellationToken).ConfigureAwait(false);
            await process.WaitForExitAsync(cancellationToken).ConfigureAwait(false);
            if (process.ExitCode != 0)
            {
                return new AgentAvailability(false, null, missingMessage);
            }

            string version = stdout.Split(['\r', '\n'], StringSplitOptions.RemoveEmptyEntries).FirstOrDefault()?.Trim() ?? "installed";
            return new AgentAvailability(true, version, "Ready");
        }
        catch (Exception)
        {
            return new AgentAvailability(false, null, missingMessage);
        }
    }
}
