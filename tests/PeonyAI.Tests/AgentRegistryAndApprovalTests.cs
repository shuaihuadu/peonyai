// Copyright (c) ShuaiHua Du. All rights reserved.

using PeonyAI.Abstractions.Agents;
using PeonyAI.Abstractions.Approvals;
using PeonyAI.AgentClientProtocol;
using PeonyAI.Agents;
using PeonyAI.Antigravity;
using PeonyAI.Approvals;
using PeonyAI.ClaudeCode;
using PeonyAI.Codex;
using PeonyAI.Extensions;
using PeonyAI.GithubCopilot;
using PeonyAI.Models;
using PeonyAI.PiAgent;
using PeonyAI.Storage;
using PeonyAI.Tools;

namespace PeonyAI.Tests;

[TestClass]
public sealed class AgentRegistryAndApprovalTests
{
    [TestMethod]
    public void AgentRegistry_ListsBuiltInPeonyFirstAndAllFiveExternalRuntimes()
    {
        // Arrange
        string tempRoot = Path.Combine(Path.GetTempPath(), $"peonyai-reg-{Guid.NewGuid():N}");
        PeonySqliteStore store = new(Path.Combine(tempRoot, "peonyai.db"));
        ChatClientFactory factory = new(new InMemoryModelSecretStore(), new StubHttpClientFactory());
        FileGuardService fileGuard = new(store, Path.Combine(tempRoot, "checkpoints"));
        InMemoryApprovalBroker approvalBroker = new();
        SkillDirectoryScanner skillScanner = new(store);
        IAgentAdapter[] adapters =
        [
            new CodexAgentAdapter(approvalBroker),
            new ClaudeCodeAgentAdapter(),
            new GithubCopilotAgentAdapter(approvalBroker),
            new PiAgentAdapter(),
            new AntigravityAgentAdapter(approvalBroker),
            new PeonyBuiltInAgentAdapter(store, factory, fileGuard, approvalBroker, skillScanner),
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
        AgentInstallResult peonyResult = await installer.InstallLatestAsync("peony").ConfigureAwait(false);
        AgentInstallResult acpResult = await installer.InstallLatestAsync("acp").ConfigureAwait(false);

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

    private sealed class StubHttpClientFactory : IHttpClientFactory
    {
        public HttpClient CreateClient(string name) => new();
    }
}
