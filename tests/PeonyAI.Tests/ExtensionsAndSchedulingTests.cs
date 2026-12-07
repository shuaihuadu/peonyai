// Copyright (c) ShuaiHua Du. All rights reserved.

using PeonyAI.Abstractions.Agents;
using PeonyAI.Abstractions.Extensions;
using PeonyAI.ClaudeCode;
using PeonyAI.Codex;
using PeonyAI.Extensions;
using PeonyAI.Scheduling;
using PeonyAI.Storage;

namespace PeonyAI.Tests;

[TestClass]
public sealed class ExtensionsAndSchedulingTests
{
    private string _tempRoot = string.Empty;
    private PeonySqliteStore _store = null!;

    [TestInitialize]
    public async Task InitializeAsync()
    {
        this._tempRoot = Path.Combine(Path.GetTempPath(), $"peonyai-ext-{Guid.NewGuid():N}");
        Directory.CreateDirectory(this._tempRoot);
        this._store = new PeonySqliteStore(Path.Combine(this._tempRoot, "peonyai.db"));
        await this._store.InitializeAsync().ConfigureAwait(false);
    }

    [TestCleanup]
    public void Cleanup()
    {
        if (Directory.Exists(this._tempRoot))
        {
            Directory.Delete(this._tempRoot, recursive: true);
        }
    }

    [TestMethod]
    public async Task SkillDirectoryScanner_ScansMultipleDirectoriesAndPersistsToggleAsync()
    {
        // Arrange
        string skillDirA = Path.Combine(this._tempRoot, "skills-a", "weekly-report");
        string skillDirB = Path.Combine(this._tempRoot, "skills-b", "excel-clean");
        Directory.CreateDirectory(skillDirA);
        Directory.CreateDirectory(skillDirB);

        await File.WriteAllTextAsync(
            Path.Combine(skillDirA, "SKILL.md"),
            """
            ---
            name: Weekly Report
            description: Summarize weekly notes into a concise brief.
            ---
            # Weekly Report
            """).ConfigureAwait(false);

        await File.WriteAllTextAsync(
            Path.Combine(skillDirB, "SKILL.md"),
            "# Excel Cleaner\nRemove duplicates from spreadsheets.").ConfigureAwait(false);

        await this._store.AddSkillPathAsync(Path.Combine(this._tempRoot, "skills-a")).ConfigureAwait(false);
        await this._store.AddSkillPathAsync(Path.Combine(this._tempRoot, "skills-b")).ConfigureAwait(false);

        SkillDirectoryScanner scanner = new(this._store);

        // Act
        IReadOnlyList<SkillDescriptor> beforeToggle = await scanner.ScanAsync().ConfigureAwait(false);
        await scanner.SetSkillEnabledAsync("weekly-report", false).ConfigureAwait(false);
        IReadOnlyList<SkillDescriptor> afterToggle = await scanner.ScanAsync().ConfigureAwait(false);

        // Assert
        SkillDescriptor? weeklyBefore = beforeToggle.FirstOrDefault(static s => s.Id == "weekly-report");
        SkillDescriptor? excelBefore = beforeToggle.FirstOrDefault(static s => s.Id == "excel-clean");
        SkillDescriptor? weeklyAfter = afterToggle.FirstOrDefault(static s => s.Id == "weekly-report");

        Assert.IsNotNull(weeklyBefore);
        Assert.AreEqual("Weekly Report", weeklyBefore.Name);
        Assert.AreEqual("Summarize weekly notes into a concise brief.", weeklyBefore.Description);
        Assert.IsTrue(weeklyBefore.Enabled);

        Assert.IsNotNull(excelBefore);
        Assert.AreEqual("Excel Cleaner", excelBefore.Name);

        Assert.IsNotNull(weeklyAfter);
        Assert.IsFalse(weeklyAfter.Enabled);
    }

    [TestMethod]
    public void ScheduleCadenceMatcher_MatchesDailyWeekdayWeeklyAndMonthlyCadences()
    {
        // Arrange
        DateTimeOffset fridayEvening = new(2026, 12, 11, 17, 30, 0, TimeSpan.FromHours(8));
        DateTimeOffset saturdayMorning = new(2026, 12, 12, 9, 30, 0, TimeSpan.FromHours(8));
        DateTimeOffset firstOfMonth = new(2026, 12, 1, 10, 0, 0, TimeSpan.FromHours(8));

        // Act & Assert
        Assert.IsTrue(ScheduleCadenceMatcher.IsDueAt("每天 17:30", fridayEvening));
        Assert.IsFalse(ScheduleCadenceMatcher.IsDueAt("每天 09:00", fridayEvening));
        Assert.IsTrue(ScheduleCadenceMatcher.IsDueAt("每周五 17:30", fridayEvening));
        Assert.IsFalse(ScheduleCadenceMatcher.IsDueAt("每个工作日 09:30", saturdayMorning));
        Assert.IsTrue(ScheduleCadenceMatcher.IsDueAt("每月 1 日 10:00", firstOfMonth));
    }

    [TestMethod]
    public void McpClientManager_SplitsCommandLineAndExtractsTools()
    {
        // Arrange
        const string Command = "npx -y \"@modelcontextprotocol/server-filesystem\" '~/My Docs'";
        const string ToolsJson = """{"jsonrpc":"2.0","id":2,"result":{"tools":[{"name":"read_file"},{"name":"list_directory"}]}}""";

        // Act
        IReadOnlyList<string> args = McpClientManager.SplitCommandLine(Command);
        IReadOnlyList<string> tools = McpClientManager.ExtractToolNames(ToolsJson);

        // Assert
        Assert.AreEqual(4, args.Count);
        Assert.AreEqual("@modelcontextprotocol/server-filesystem", args[2]);
        Assert.AreEqual("~/My Docs", args[3]);
        Assert.AreEqual(2, tools.Count);
        Assert.AreEqual("read_file", tools[0]);
        Assert.AreEqual("list_directory", tools[1]);
    }

    [TestMethod]
    public void ExternalAdapters_ParseClaudeAndCodexJsonlFrames()
    {
        // Arrange
        const string ClaudeAssistant = """{"type":"assistant","session_id":"sess-42","message":{"content":[{"type":"text","text":"Hello from Claude"},{"type":"tool_use","name":"Read"}]}}""";
        const string CodexThread = """{"type":"thread.started","thread_id":"th-99"}""";
        const string CodexMessage = """{"type":"item.completed","item":{"type":"agent_message","text":"Done by Codex"}}""";

        // Act
        IReadOnlyList<AgentRunEvent> claudeEvents = ClaudeCodeAgentAdapter.ParseStreamJsonLine(ClaudeAssistant);
        IReadOnlyList<AgentRunEvent> codexThreadEvents = CodexAgentAdapter.ParseJsonlLine(CodexThread);
        IReadOnlyList<AgentRunEvent> codexMsgEvents = CodexAgentAdapter.ParseJsonlLine(CodexMessage);

        // Assert
        Assert.AreEqual("sess-42", claudeEvents.OfType<SessionBoundEvent>().Single().ExternalSessionId);
        Assert.AreEqual("Hello from Claude", claudeEvents.OfType<TextDeltaEvent>().Single().Delta);
        Assert.IsTrue(claudeEvents.OfType<StepUpdatedEvent>().Any());
        Assert.AreEqual("th-99", codexThreadEvents.OfType<SessionBoundEvent>().Single().ExternalSessionId);
        Assert.AreEqual("Done by Codex", codexMsgEvents.OfType<TextDeltaEvent>().Single().Delta);
    }

    [TestMethod]
    public void CodexAppServer_ReplayFramesBindThreadStreamDeltaAndExtractApprovalRequest()
    {
        // Arrange
        string[] transcript =
        [
            """{"jsonrpc":"2.0","id":2,"result":{"thread":{"id":"thr-100"}}}""",
            """{"jsonrpc":"2.0","method":"item/agentMessage/delta","params":{"delta":"Planning edits..."}}""",
            """{"jsonrpc":"2.0","id":42,"method":"item/commandExecution/requestApproval","params":{"command":"python clean.py"}}""",
            """{"jsonrpc":"2.0","method":"item/completed","params":{"item":{"type":"fileChange"}}}""",
            """{"jsonrpc":"2.0","method":"turn/completed","params":{"status":"completed"}}""",
        ];

        // Act
        List<AgentRunEvent> allEvents = [];
        string? capturedThread = null;
        CodexApprovalPrompt? capturedApproval = null;

        foreach (string line in transcript)
        {
            CodexAppServerFrame frame = CodexAgentAdapter.ParseAppServerMessage(line);
            allEvents.AddRange(frame.Events);
            capturedThread ??= frame.ThreadId;
            capturedApproval ??= frame.PendingApproval;
        }

        // Assert
        Assert.AreEqual("thr-100", capturedThread);
        Assert.AreEqual("Planning edits...", allEvents.OfType<TextDeltaEvent>().Single().Delta);
        Assert.IsNotNull(capturedApproval);
        Assert.AreEqual(42L, capturedApproval.JsonRpcId);
        Assert.IsTrue(capturedApproval.Preview.Contains("python clean.py", StringComparison.Ordinal));
        Assert.IsTrue(allEvents.OfType<StepUpdatedEvent>().Any());
        Assert.IsTrue(allEvents.OfType<RunCompletedEvent>().Any());
    }

    [TestMethod]
    public async Task RuntimeEnvironmentService_DetectsCoreRuntimesAndPersistsCustomPathsAsync()
    {
        // Arrange
        RuntimeEnvironmentService service = new(this._store);

        // Act
        IReadOnlyList<RuntimeEnvironmentStatus> detected = await service.DetectAllAsync().ConfigureAwait(false);
        RuntimeEnvironmentStatus? updated = await service.SetCustomPathAsync("java", "/custom/jdk/bin/java").ConfigureAwait(false);
        string resolvedJava = await service.ResolveExecutableAsync("java").ConfigureAwait(false);
        RuntimeEnvironmentStatus? cleared = await service.SetCustomPathAsync("java", null).ConfigureAwait(false);

        // Assert
        Assert.AreEqual(6, detected.Count);
        Assert.IsTrue(detected.Any(static e => e.Id == "dotnet" && e.IsAvailable));
        Assert.IsNotNull(updated);
        Assert.AreEqual("/custom/jdk/bin/java", updated.CustomPath);
        Assert.AreEqual("/custom/jdk/bin/java", resolvedJava);
        Assert.IsNotNull(cleared);
        Assert.IsNull(cleared.CustomPath);
    }
}
