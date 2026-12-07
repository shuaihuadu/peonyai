// Copyright (c) ShuaiHua Du. All rights reserved.

using PeonyAI.Abstractions.Agents;
using PeonyAI.Abstractions.Approvals;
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
            new AntigravityAgentAdapter(),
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
