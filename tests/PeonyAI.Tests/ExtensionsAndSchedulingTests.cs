// Copyright (c) ShuaiHua Du. All rights reserved.

using PeonyAI.ClaudeCode;
using PeonyAI.Codex;

namespace PeonyAI.Tests;

[TestClass]
public sealed class ExtensionsAndSchedulingTests
{
    [TestMethod]
    public void ScheduleTriggerMatcher_MatchesSelectedWeekdaysAndOneTimeDate()
    {
        // Arrange
        TimeZoneInfo zone = TimeZoneResolver.ResolveTimeZone("Asia/Shanghai");
        DateTimeOffset monday = new(2026, 12, 7, 1, 0, 20, TimeSpan.Zero);
        DateTimeOffset runningSince = monday.AddHours(-1);
        ScheduleTrigger once = new(ScheduleTriggerKind.Once, new TimeOnly(9, 0), new DateOnly(2026, 12, 7));
        ScheduleTrigger weekly = new(ScheduleTriggerKind.Weekly, new TimeOnly(9, 0), Weekdays: [DayOfWeek.Monday, DayOfWeek.Wednesday]);

        // Act & Assert
        Assert.IsTrue(ScheduleTriggerMatcher.IsDueAt(once, zone, monday, runningSince));
        Assert.IsFalse(ScheduleTriggerMatcher.IsDueAt(once, zone, monday.AddDays(1), runningSince));
        Assert.IsFalse(ScheduleTriggerMatcher.IsDueAt(once, zone, monday, monday.AddSeconds(-5)));
        Assert.IsTrue(ScheduleTriggerMatcher.IsDueAt(weekly, zone, monday, runningSince));
        Assert.IsFalse(ScheduleTriggerMatcher.IsDueAt(weekly, zone, monday.AddDays(1), runningSince));
        Assert.IsTrue(ScheduleTriggerMatcher.IsDueAt(weekly, zone, monday.AddDays(2), runningSince));
    }

    [TestMethod]
    public void ScheduleTriggerMatcher_SkipsMissedIntervalsWithoutReanchoring()
    {
        // Arrange
        DateTimeOffset start = new(2026, 12, 20, 9, 0, 0, TimeSpan.Zero);
        ScheduleTrigger trigger = new(ScheduleTriggerKind.Interval, StartAt: start, IntervalMinutes: 15);
        ScheduleTrigger hourly = trigger with { IntervalMinutes = 120 };
        DateTimeOffset reopened = start.AddMinutes(22);

        // Act & Assert
        Assert.IsFalse(ScheduleTriggerMatcher.IsDueAt(trigger, TimeZoneInfo.Utc, start.AddMinutes(-15), start.AddDays(-1)));
        Assert.IsTrue(ScheduleTriggerMatcher.IsDueAt(trigger, TimeZoneInfo.Utc, start, start));
        Assert.IsFalse(ScheduleTriggerMatcher.IsDueAt(trigger, TimeZoneInfo.Utc, reopened, reopened));
        Assert.IsTrue(ScheduleTriggerMatcher.IsDueAt(trigger, TimeZoneInfo.Utc, start.AddMinutes(30).AddSeconds(20), reopened));
        Assert.IsFalse(ScheduleTriggerMatcher.IsDueAt(trigger, TimeZoneInfo.Utc, start.AddMinutes(30).AddSeconds(20), start.AddMinutes(30).AddSeconds(5)));
        Assert.IsFalse(ScheduleTriggerMatcher.IsDueAt(hourly, TimeZoneInfo.Utc, start.AddHours(1), reopened));
        Assert.IsTrue(ScheduleTriggerMatcher.IsDueAt(hourly, TimeZoneInfo.Utc, start.AddHours(2), reopened));
    }

    [TestMethod]
    public void ScheduleTriggerMatcher_MatchesDailyAndMonthlyDates()
    {
        // Arrange
        DateTimeOffset aprilEnd = new(2026, 4, 30, 10, 0, 0, TimeSpan.Zero);
        DateTimeOffset runningSince = aprilEnd.AddHours(-1);
        ScheduleTrigger daily = new(ScheduleTriggerKind.Daily, new TimeOnly(10, 0));
        ScheduleTrigger monthly = new(ScheduleTriggerKind.Monthly, daily.Time, DayOfMonth: 31);

        // Act & Assert
        Assert.IsTrue(ScheduleTriggerMatcher.IsDueAt(daily, TimeZoneInfo.Utc, aprilEnd, runningSince));
        Assert.IsFalse(ScheduleTriggerMatcher.IsDueAt(daily, TimeZoneInfo.Utc, aprilEnd.AddMinutes(1), runningSince));
        Assert.IsFalse(ScheduleTriggerMatcher.IsDueAt(monthly, TimeZoneInfo.Utc, aprilEnd, runningSince));
        Assert.IsTrue(ScheduleTriggerMatcher.IsDueAt(monthly, TimeZoneInfo.Utc, aprilEnd.AddDays(31), runningSince));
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
            """{"jsonrpc":"2.0","method":"item/started","params":{"item":{"id":"item-1","type":"commandExecution","status":"inProgress"}}}""",
            """{"jsonrpc":"2.0","method":"item/completed","params":{"item":{"id":"item-1","type":"commandExecution","status":"failed","exitCode":1}}}""",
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
        StepUpdatedEvent[] toolUpdates = allEvents.OfType<StepUpdatedEvent>().Where(item => item.StepId == "codex-tool-item-1").ToArray();
        CollectionAssert.AreEqual(new[] { "in_progress", "failed" }, toolUpdates.Select(item => item.ToolStatus).ToArray());
        Assert.AreEqual("Exit code: 1", toolUpdates[1].Detail);
        Assert.IsTrue(allEvents.OfType<RunCompletedEvent>().Any());
    }

    [TestMethod]
    public void ScheduleTriggerMatcher_DoesNotShiftSkippedTimesOrRepeatAmbiguousTimes()
    {
        // Arrange
        TimeZoneInfo zone = TimeZoneResolver.ResolveTimeZone("America/New_York");
        DateTimeOffset firstOccurrence = new(2026, 11, 1, 5, 30, 0, TimeSpan.Zero);
        DateTimeOffset springForward = new(2026, 3, 8, 7, 30, 0, TimeSpan.Zero);
        DateTimeOffset runningSince = springForward.AddDays(-1);
        ScheduleTrigger daily = new(ScheduleTriggerKind.Daily, new TimeOnly(1, 30));

        // Act & Assert
        Assert.IsTrue(ScheduleTriggerMatcher.IsDueAt(daily, zone, firstOccurrence, runningSince));
        Assert.IsFalse(ScheduleTriggerMatcher.IsDueAt(daily, zone, firstOccurrence.AddHours(1), runningSince));
        Assert.IsFalse(ScheduleTriggerMatcher.IsDueAt(daily with { Time = new TimeOnly(2, 30) }, zone, springForward, runningSince));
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
