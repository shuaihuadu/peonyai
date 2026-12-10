// Copyright (c) ShuaiHua Du. All rights reserved.

using PeonyAI.AgentClientProtocol;
using PeonyAI.Antigravity;
using PeonyAI.ClaudeCode;
using PeonyAI.Codex;
using PeonyAI.GithubCopilot;
using PeonyAI.PiAgent;

namespace PeonyAI.Tests;

[TestClass]
public sealed class AgentRegistryAndApprovalTests
{
    [TestMethod]
    public void SharedContracts_AreDefinedInAbstractions()
    {
        // Arrange
        Type[] contracts =
        [
            typeof(TaskRecord), typeof(TaskEventRecord),
            typeof(AgentRegisterStatus), typeof(AgentCatalog),
            typeof(IntegratedAgentUpdateCheckResult), typeof(IntegratedAgentInstallResult),
            typeof(RuntimeEnvironmentStatus), typeof(RuntimeInstallResult),
            typeof(ModelConnectionTestResult), typeof(OperationResult<>),
        ];

        // Act
        string?[] declaringAssemblies = contracts.Select(contract => contract.Assembly.GetName().Name).ToArray();

        // Assert
        foreach (string? assemblyName in declaringAssemblies)
        {
            Assert.AreEqual("PeonyAI.Abstractions", assemblyName);
        }
    }

    [TestMethod]
    public void AgentRegistry_ListsBuiltInPeonyFirstAndAllFiveExternalRuntimes()
    {
        // Arrange
        string tempRoot = Path.Combine(Path.GetTempPath(), $"peonyai-reg-{Guid.NewGuid():N}");
        PeonySqliteStore store = new(Path.Combine(tempRoot, "peonyai.db"));
        ChatClientFactory factory = new(new InMemoryModelSecretStore(), new StubHttpClientFactory());
        FileGuardService fileGuard = new(store, Path.Combine(tempRoot, "checkpoints"));
        InMemoryApprovalBroker approvalBroker = new();
        DefaultApprovalPolicy approvalPolicy = new(approvalBroker);
        SkillDirectoryScanner skillScanner = new(store, store);
        IAgentAdapter[] adapters =
        [
            new CodexAgentAdapter(ExternalProcessRunner.Shared, StdioJsonRpcClientFactory.Shared, approvalPolicy),
            new ClaudeCodeAgentAdapter(ExternalProcessRunner.Shared),
            new GithubCopilotAgentAdapter(approvalPolicy),
            new PiAgentAdapter(ExternalProcessRunner.Shared),
            new AntigravityAgentAdapter(ExternalProcessRunner.Shared, StdioJsonRpcClientFactory.Shared, approvalPolicy, fileGuard),
            new PeonyAgentAdapter(store, factory, fileGuard, approvalBroker, skillScanner),
        ];
        AgentRegistry registry = new(adapters);

        // Act
        IReadOnlyList<IAgentAdapter> ordered = registry.ListAdapters();

        // Assert
        Assert.AreEqual(6, ordered.Count);
        Assert.AreEqual("peony", ordered[0].Descriptor.Id);
        Assert.IsNotNull(registry.FindById("codex"));
        Assert.IsNotNull(registry.FindById("claude-code"));
        Assert.IsNotNull(registry.FindById("github-copilot"));
        Assert.IsNotNull(registry.FindById("pi-agent"));
        Assert.IsNotNull(registry.FindById("antigravity"));
    }

    [TestMethod]
    public void AcpAgentAdapter_ParsesSessionUpdatesAndPermissionRequests()
    {
        // Arrange
        const string ChunkLine = """{"jsonrpc":"2.0","method":"session/update","params":{"sessionId":"s1","update":{"sessionUpdate":"agent_message_chunk","content":{"type":"text","text":"Hello ACP!"}}}}""";
        const string ToolLine = """{"jsonrpc":"2.0","method":"session/update","params":{"sessionId":"s1","update":{"sessionUpdate":"tool_call","toolCallId":"tc-1","title":"Read README.md","status":"completed"}}}""";
        const string PermissionLine = """{"jsonrpc":"2.0","id":7,"method":"session/request_permission","params":{"sessionId":"s1","toolCall":{"toolCallId":"tc-2","title":"Edit config.json","rawInput":{"path":"config.json"}},"options":[{"optionId":"opt-allow","name":"Allow once","kind":"allow_once"},{"optionId":"opt-always","name":"Allow always","kind":"allow_always"},{"optionId":"opt-reject","name":"Reject","kind":"reject_once"}]}}""";

        // Act
        AcpProtocolFrame chunkFrame = AcpAgentAdapter.ParseFrame(ChunkLine);
        AcpProtocolFrame toolFrame = AcpAgentAdapter.ParseFrame(ToolLine);
        AcpProtocolFrame permissionFrame = AcpAgentAdapter.ParseFrame(PermissionLine);

        // Assert
        TextDeltaEvent delta = Assert.IsInstanceOfType<TextDeltaEvent>(chunkFrame.Events[0]);
        Assert.AreEqual("Hello ACP!", delta.Delta);

        StepUpdatedEvent step = Assert.IsInstanceOfType<StepUpdatedEvent>(toolFrame.Events[0]);
        Assert.AreEqual("Read README.md", step.Summary);
        Assert.IsTrue(step.Completed);

        Assert.IsNotNull(permissionFrame.PermissionPrompt);
        Assert.AreEqual("Edit config.json", permissionFrame.PermissionPrompt.ActionTitle);
        Assert.AreEqual("opt-allow", AcpAgentAdapter.SelectPermissionOption(permissionFrame.PermissionPrompt.Options, ApprovalAction.AllowOnce));
        Assert.AreEqual("opt-always", AcpAgentAdapter.SelectPermissionOption(permissionFrame.PermissionPrompt.Options, ApprovalAction.AllowSession));
        Assert.AreEqual("opt-reject", AcpAgentAdapter.SelectPermissionOption(permissionFrame.PermissionPrompt.Options, ApprovalAction.Deny));
    }

    [TestMethod]
    public async Task AgentRuntimeInstaller_MapsSupportedNpmPackagesAndHandlesBuiltInAsync()
    {
        // Arrange
        AgentRuntimeInstaller installer = new();

        // Act
        bool hasCodex = AgentRuntimeInstaller.TryGetNpmPackage("codex", out string codexPkg);
        bool hasClaude = AgentRuntimeInstaller.TryGetNpmPackage("claude-code", out string claudePkg);
        bool hasCopilot = AgentRuntimeInstaller.TryGetNpmPackage("github-copilot", out string copilotPkg);
        bool hasPi = AgentRuntimeInstaller.TryGetNpmPackage("pi-agent", out string piPkg);
        IntegratedAgentInstallResult peonyResult = await installer.InstallLatestAsync("peony").ConfigureAwait(false);
        IntegratedAgentInstallResult acpResult = await installer.InstallLatestAsync("acp").ConfigureAwait(false);

        // Assert
        Assert.IsTrue(hasCodex);
        Assert.AreEqual("@openai/codex@latest", codexPkg);
        Assert.IsTrue(hasClaude);
        Assert.AreEqual("@anthropic-ai/claude-code@latest", claudePkg);
        Assert.IsTrue(hasCopilot);
        Assert.AreEqual("@github/copilot@latest", copilotPkg);
        Assert.IsTrue(hasPi);
        Assert.AreEqual("@mariozechner/pi-coding-agent@latest", piPkg);
        Assert.IsTrue(peonyResult.Success);
        Assert.IsFalse(acpResult.Success);
        Assert.AreEqual("2.1.337", AgentRuntimeInstaller.ExtractSemVer("2.1.337 (Claude Code)"));
        Assert.IsFalse(AgentRuntimeInstaller.IsNewerVersion("2.1.337 (Claude Code)", "2.1.337"));
        Assert.IsTrue(AgentRuntimeInstaller.IsNewerVersion("2.1.19 (Claude Code)", "2.1.337"));
        Assert.IsFalse(AgentRuntimeInstaller.IsNewerVersion("2.2.0", "2.1.337"));
    }

    [TestMethod]
    public async Task InMemoryApprovalBroker_ResumesPendingRequestOnDecisionAsync()
    {
        // Arrange
        InMemoryApprovalBroker broker = new();
        Guid approvalId = Guid.CreateVersion7();
        ApprovalRequest request = new(approvalId, Guid.CreateVersion7(), "确认执行", "运行整理脚本", "python clean.py");

        // Act
        Task<ApprovalDecision> waitTask = broker.RequestApprovalAsync(request);
        bool submitted = broker.SubmitDecision(approvalId, new ApprovalDecision(ApprovalAction.AllowSession, "ok"));
        ApprovalDecision decision = await waitTask.ConfigureAwait(false);

        // Assert
        Assert.IsTrue(submitted);
        Assert.AreEqual(ApprovalAction.AllowSession, decision.Action);
        Assert.IsFalse(broker.SubmitDecision(approvalId, new ApprovalDecision(ApprovalAction.Deny)));
    }

    [TestMethod]
    [DoNotParallelize]
    public async Task GithubCopilot_CheckAvailability_UsesBundledRuntimeWithoutGlobalCliAsync()
    {
        // Arrange
        GithubCopilotAgentAdapter adapter = new(new DefaultApprovalPolicy(null));
        string? originalPath = Environment.GetEnvironmentVariable("PATH");
        string? originalRuntimePath = Environment.GetEnvironmentVariable("COPILOT_CLI_PATH");
        string? originalConnection = Environment.GetEnvironmentVariable("COPILOT_SDK_DEFAULT_CONNECTION");
        try
        {
            Environment.SetEnvironmentVariable("PATH", Path.Combine(Path.GetTempPath(), $"peonyai-no-cli-{Guid.NewGuid():N}"));
            Environment.SetEnvironmentVariable("COPILOT_CLI_PATH", null);
            Environment.SetEnvironmentVariable("COPILOT_SDK_DEFAULT_CONNECTION", "inprocess");

            // Act
            AgentAvailability availability = await adapter.CheckAvailabilityAsync().ConfigureAwait(false);

            // Assert
            Assert.IsTrue(availability.IsAvailable, availability.Message);
            Assert.IsFalse(string.IsNullOrWhiteSpace(availability.Version));
        }
        finally
        {
            Environment.SetEnvironmentVariable("PATH", originalPath);
            Environment.SetEnvironmentVariable("COPILOT_CLI_PATH", originalRuntimePath);
            Environment.SetEnvironmentVariable("COPILOT_SDK_DEFAULT_CONNECTION", originalConnection);
        }
    }

    [TestMethod]
    [DoNotParallelize]
    public async Task GithubCopilot_CheckAvailability_RejectsMissingSpawnedRuntimeAsync()
    {
        // Arrange
        GithubCopilotAgentAdapter adapter = new(new DefaultApprovalPolicy(null));
        string? originalRuntimePath = Environment.GetEnvironmentVariable("COPILOT_CLI_PATH");
        string? originalConnection = Environment.GetEnvironmentVariable("COPILOT_SDK_DEFAULT_CONNECTION");
        try
        {
            Environment.SetEnvironmentVariable("COPILOT_CLI_PATH", Path.Combine(Path.GetTempPath(), $"peonyai-missing-runtime-{Guid.NewGuid():N}"));
            Environment.SetEnvironmentVariable("COPILOT_SDK_DEFAULT_CONNECTION", "inprocess");

            // Act
            AgentAvailability availability = await adapter.CheckAvailabilityAsync().ConfigureAwait(false);

            // Assert
            Assert.IsFalse(availability.IsAvailable);
            Assert.IsNotNull(availability.Message);
            StringAssert.Contains(availability.Message, "Copilot SDK runtime is unavailable:");
        }
        finally
        {
            Environment.SetEnvironmentVariable("COPILOT_CLI_PATH", originalRuntimePath);
            Environment.SetEnvironmentVariable("COPILOT_SDK_DEFAULT_CONNECTION", originalConnection);
        }
    }

    [TestMethod]
    public async Task GithubCopilot_CheckAvailability_PropagatesCancellationAsync()
    {
        // Arrange
        GithubCopilotAgentAdapter adapter = new(new DefaultApprovalPolicy(null));
        using CancellationTokenSource cancellation = new();
        cancellation.Cancel();

        // Act
        // Assert
        await Assert.ThrowsAsync<OperationCanceledException>(() => adapter.CheckAvailabilityAsync(cancellation.Token)).ConfigureAwait(false);
    }

    private sealed class StubHttpClientFactory : IHttpClientFactory
    {
        public HttpClient CreateClient(string name) => new();
    }
}
