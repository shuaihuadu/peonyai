// Copyright (c) ShuaiHua Du. All rights reserved.

using PeonyAI.ClaudeCode;
using PeonyAI.Codex;

namespace PeonyAI.Tests;

[TestClass]
public sealed class ExtensionsAndSchedulingTests
{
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
    public void ScheduleCadenceMatcher_MatchesEnglishWeeklyAndMonthlyCadences()
    {
        // Arrange
        DateTimeOffset fridayEvening = new(2026, 12, 11, 17, 30, 0, TimeSpan.Zero);
        DateTimeOffset mondayMorning = new(2026, 12, 7, 9, 0, 0, TimeSpan.Zero);
        DateTimeOffset firstOfMonth = new(2026, 12, 1, 10, 0, 0, TimeSpan.Zero);

        // Act & Assert
        Assert.IsTrue(ScheduleCadenceMatcher.IsDueAt("Daily 17:30", fridayEvening));
        Assert.IsTrue(ScheduleCadenceMatcher.IsDueAt("Weekdays 09:00", mondayMorning));
        Assert.IsTrue(ScheduleCadenceMatcher.IsDueAt("Weekly Fri 17:30", fridayEvening));
        Assert.IsTrue(ScheduleCadenceMatcher.IsDueAt("Weekly Monday 09:00", mondayMorning));
        Assert.IsFalse(ScheduleCadenceMatcher.IsDueAt("Weekly Monday 17:30", fridayEvening));
        Assert.IsTrue(ScheduleCadenceMatcher.IsDueAt("Monthly 1st 10:00", firstOfMonth));
        Assert.IsTrue(ScheduleCadenceMatcher.IsDueAt("Monthly 1 10:00", firstOfMonth));
    }

    [TestMethod]
    public void TimeZoneResolver_FormatsContextWithOffsetAndIanaId()
    {
        // Arrange
        DateTimeOffset utcInstant = new(2026, 12, 9, 5, 45, 0, TimeSpan.Zero);
        TimeZoneInfo tokyo = TimeZoneResolver.ResolveTimeZone("Asia/Tokyo");

        // Act
        string formatted = TimeZoneResolver.FormatLocalTimeContext(utcInstant, tokyo);

        // Assert
        Assert.IsTrue(TimeZoneResolver.IsValidTimeZoneId("Asia/Tokyo"));
        Assert.IsFalse(TimeZoneResolver.IsValidTimeZoneId("Mars/Olympus_Mons"));
        Assert.AreEqual("2026-12-09 14:45:00 +09:00 (Asia/Tokyo)", formatted);
    }
}
