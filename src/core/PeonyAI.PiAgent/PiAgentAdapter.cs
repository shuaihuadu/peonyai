// Copyright (c) ShuaiHua Du. All rights reserved.

namespace PeonyAI.PiAgent;

/// <summary>
/// Pi Agent 本机智能体运行时适配器。
/// </summary>
/// <param name="processRunner">外部进程运行器。</param>
public sealed class PiAgentAdapter(IExternalProcessRunner processRunner) : IAgentAdapter
{
    private static readonly AgentDescriptor descriptorInstance = new(
        "pi-agent",
        "Pi Agent",
        "Pi Agent 本机运行时",
        AgentOrigin.External,
        "#7c3aed",
        new AgentCapabilities(true, true, true, false));

    /// <inheritdoc />
    public AgentDescriptor Descriptor => descriptorInstance;

    /// <inheritdoc />
    public Task<AgentAvailability> CheckAvailabilityAsync(CancellationToken cancellationToken = default)
    {
        return processRunner.ProbeAsync(
            "pi",
            "--version",
            "Install Pi Agent CLI (`pi`) to enable this runtime.",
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
            yield return new RunFailedEvent("runtime_unavailable", availability.Message ?? "Pi Agent CLI is not installed.");
            yield break;
        }

        List<string> args = ["-p", request.Prompt];
        yield return new StepUpdatedEvent("pi-start", "已启动本机 Pi Agent", $"Working directory: {request.FolderPath}", true);

        StringBuilder stderr = new();
        bool receivedText = false;

        await foreach (string line in processRunner.StreamLinesAsync(
            "pi",
            args,
            request.FolderPath,
            stderr,
            request.EnvironmentVariables,
            cancellationToken).ConfigureAwait(false))
        {
            receivedText = true;
            yield return new TextDeltaEvent(line + "\n");
        }

        if (!receivedText && stderr.Length > 0)
        {
            yield return new RunFailedEvent("pi_cli_error", stderr.ToString().Trim());
            yield break;
        }

        yield return new RunCompletedEvent("Completed");
    }
}
