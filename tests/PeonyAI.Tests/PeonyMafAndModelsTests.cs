// Copyright (c) ShuaiHua Du. All rights reserved.

using System.Net;
using System.Text;
using System.Text.Json;
using Microsoft.AspNetCore.Http;
using Microsoft.Extensions.AI;
using PeonyAI.ClaudeCode;
using PeonyAI.Models;

namespace PeonyAI.Tests;

[TestClass]
public sealed class PeonyMafAndModelsTests
{
    private string _tempDir = string.Empty;
    private PeonySqliteStore _store = null!;
    private FileGuardService _fileGuard = null!;
    private InMemoryApprovalBroker _approvalBroker = null!;
    private SkillDirectoryScanner _skillScanner = null!;

    [TestInitialize]
    public async Task InitializeAsync()
    {
        this._tempDir = Path.Combine(Path.GetTempPath(), $"peonyai-maf-{Guid.NewGuid():N}");
        Directory.CreateDirectory(this._tempDir);
        this._store = new PeonySqliteStore(Path.Combine(this._tempDir, "peonyai.db"));
        await this._store.InitializeAsync().ConfigureAwait(false);
        this._fileGuard = new FileGuardService(this._store, Path.Combine(this._tempDir, "checkpoints"));
        this._approvalBroker = new InMemoryApprovalBroker();
        this._skillScanner = new SkillDirectoryScanner(this._store, this._store);
    }

    [TestCleanup]
    public void Cleanup()
    {
        Microsoft.Data.Sqlite.SqliteConnection.ClearAllPools();
        if (Directory.Exists(this._tempDir))
        {
            Directory.Delete(this._tempDir, recursive: true);
        }
    }

    [TestMethod]
    public async Task PeonyBuiltInAgentAdapter_ReturnsMissingProviderErrorWhenNoneConfiguredAsync()
    {
        // Arrange
        InMemoryModelSecretStore secrets = new();
        using FakeClaudeSseHandler handler = new();
        ChatClientFactory factory = new(secrets, new FakeHttpClientFactory(handler));
        PeonyAgentAdapter adapter = new(this._store, factory, this._fileGuard, this._approvalBroker, this._skillScanner);
        AgentRunRequest request = new(Guid.CreateVersion7(), this._tempDir, "Hello", AgentExecutionMode.PlanOnly);

        // Act
        List<AgentRunEvent> events = [];
        await foreach (AgentRunEvent evt in adapter.RunAsync(request).ConfigureAwait(false))
        {
            events.Add(evt);
        }

        // Assert
        Assert.AreEqual(1, events.Count);
        RunFailedEvent failed = Assert.IsInstanceOfType<RunFailedEvent>(events[0]);
        Assert.AreEqual("model_provider_missing", failed.ErrorCode);
    }

    [TestMethod]
    public async Task PeonyBuiltInAgentAdapter_StreamsThroughMafAndClaudeMessagesProviderAsync()
    {
        // Arrange
        ModelProviderConfig claudeConfig = new(
            "claude-default",
            "Anthropic Claude",
            ModelProviderType.ClaudeMessages,
            "https://api.anthropic.com",
            "claude-sonnet-4-5",
            true,
            DateTimeOffset.UtcNow);
        await this._store.UpsertModelProviderAsync(claudeConfig).ConfigureAwait(false);

        InMemoryModelSecretStore secrets = new();
        secrets.SetSecret(claudeConfig.Id, "sk-ant-test-key");

        using FakeClaudeSseHandler handler = new();
        ChatClientFactory factory = new(secrets, new FakeHttpClientFactory(handler));
        PeonyAgentAdapter adapter = new(this._store, factory, this._fileGuard, this._approvalBroker, this._skillScanner);
        AgentRunRequest request = new(
            Guid.CreateVersion7(),
            this._tempDir,
            "Summarize this folder",
            AgentExecutionMode.PlanOnly,
            ModelProviderId: claudeConfig.Id,
            ProfileContext: "ShuaiHua (concise)");

        // Act
        List<AgentRunEvent> events = [];
        await foreach (AgentRunEvent evt in adapter.RunAsync(request).ConfigureAwait(false))
        {
            events.Add(evt);
        }

        string combinedText = string.Concat(events.OfType<TextDeltaEvent>().Select(static e => e.Delta));

        // Assert
        RunFailedEvent? failedEvent = events.OfType<RunFailedEvent>().FirstOrDefault();
        Assert.IsNull(failedEvent, $"Unexpected RunFailedEvent: {failedEvent?.ErrorCode} - {failedEvent?.Message}");
        Assert.AreEqual("sk-ant-test-key", handler.CapturedApiKey);
        Assert.IsFalse(string.IsNullOrWhiteSpace(handler.CapturedAnthropicVersion));
        Assert.AreEqual("Hello from Peony MAF!", combinedText);
        Assert.IsTrue(events.OfType<StepUpdatedEvent>().Any());
        Assert.IsTrue(events.OfType<RunCompletedEvent>().Any());
    }

    [TestMethod]
    public async Task PeonyAgentFactory_IsolatesInstructionsNamesAndSkillSnapshotsAsync()
    {
        // Arrange
        ModelProviderConfig provider = new("claude", "Claude", ModelProviderType.ClaudeMessages,
            "https://api.anthropic.com", "test-model", true, DateTimeOffset.UtcNow);
        await this._store.UpsertModelProviderAsync(provider).ConfigureAwait(false);
        string skillsPath = Path.Combine(this._tempDir, "skills");
        foreach (string skillId in new[] { "alpha", "beta" })
        {
            string path = Path.Combine(skillsPath, skillId);
            Directory.CreateDirectory(path);
            await File.WriteAllTextAsync(Path.Combine(path, "SKILL.md"),
                $"---\nname: {skillId}\ndescription: {skillId}-skill-marker\n---\n# {skillId}").ConfigureAwait(false);
        }

        await this._store.AddSkillPathAsync(skillsPath, true).ConfigureAwait(false);
        InMemoryModelSecretStore secrets = new();
        secrets.SetSecret(provider.Id, "test-key");
        using FakeClaudeSseHandler handler = new();
        ChatClientFactory chatFactory = new(secrets, new FakeHttpClientFactory(handler));
        PeonyAgentFactory factory = new(this._store, chatFactory, this._fileGuard, this._approvalBroker, this._skillScanner);
        List<string> mutableSkills = ["alpha"];
        UserDefinedAgent definition = new("custom", "Alpha Agent", "", "#123456",
            provider.Id, provider.DefaultModel, "alpha-instruction-marker", mutableSkills, DateTimeOffset.UtcNow);
        IAgentAdapter alpha = factory.Create(definition);
        IAgentAdapter beta = factory.Create(definition with
        {
            Name = "Beta Agent",
            Instructions = "beta-instruction-marker",
            SkillIds = ["beta"],
        });
        IAgentAdapter builtin = new PeonyAgentAdapter(this._store, chatFactory, this._fileGuard, this._approvalBroker, this._skillScanner);
        mutableSkills.Clear();
        mutableSkills.Add("beta");

        // Act
        List<string> preparationMessages = [];
        foreach (IAgentAdapter adapter in new[] { alpha, beta, builtin, alpha })
        {
            List<AgentRunEvent> events = [];
            await foreach (AgentRunEvent runEvent in adapter.RunAsync(new AgentRunRequest(
                Guid.CreateVersion7(), this._tempDir, "Hello", AgentExecutionMode.PlanOnly)).ConfigureAwait(false))
            {
                events.Add(runEvent);
            }

            Assert.IsFalse(events.OfType<RunFailedEvent>().Any());
            Assert.IsTrue(events.OfType<RunCompletedEvent>().Any());
            preparationMessages.Add(JsonSerializer.Serialize(events.OfType<StepUpdatedEvent>().First()));
        }

        // Assert
        Assert.HasCount(4, handler.CapturedBodies);
        StringAssert.Contains(preparationMessages[0], "Alpha Agent");
        StringAssert.Contains(preparationMessages[1], "Beta Agent");
        foreach (int index in new[] { 0, 3 })
        {
            StringAssert.Contains(handler.CapturedBodies[index], "alpha-instruction-marker");
            StringAssert.Contains(handler.CapturedBodies[index], "alpha-skill-marker");
            Assert.IsFalse(handler.CapturedBodies[index].Contains("beta-instruction-marker", StringComparison.Ordinal));
            Assert.IsFalse(handler.CapturedBodies[index].Contains("beta-skill-marker", StringComparison.Ordinal));
        }

        StringAssert.Contains(handler.CapturedBodies[1], "beta-instruction-marker");
        StringAssert.Contains(handler.CapturedBodies[1], "beta-skill-marker");
        Assert.IsFalse(handler.CapturedBodies[1].Contains("alpha-instruction-marker", StringComparison.Ordinal));
        Assert.IsFalse(handler.CapturedBodies[1].Contains("alpha-skill-marker", StringComparison.Ordinal));
        Assert.IsFalse(handler.CapturedBodies[2].Contains("alpha-instruction-marker", StringComparison.Ordinal));
        Assert.IsFalse(handler.CapturedBodies[2].Contains("beta-instruction-marker", StringComparison.Ordinal));
        StringAssert.Contains(handler.CapturedBodies[2], "alpha-skill-marker");
        StringAssert.Contains(handler.CapturedBodies[2], "beta-skill-marker");
    }

    [TestMethod]
    [DataRow("custom")]
    [DataRow("peony-agent")]
    public async Task UserDefinedAgentResolution_AppliesToCreationContinuationAndSchedulesAsync(string agentId)
    {
        // Arrange
        ModelProviderConfig provider = new("custom-provider", "Claude", ModelProviderType.ClaudeMessages,
            "https://api.anthropic.com", "provider-model", true, DateTimeOffset.UtcNow);
        await this._store.UpsertModelProviderAsync(provider).ConfigureAwait(false);
        UserDefinedAgent definition = new(agentId, "Configured Agent", "", "#123456",
            provider.Id, "custom-model", "custom-business-instruction", [], DateTimeOffset.UtcNow);
        await this._store.UpsertUserDefinedAgentAsync(definition).ConfigureAwait(false);
        FolderInfo folder = await this._store.UpsertFolderAsync(this._tempDir, "Workspace").ConfigureAwait(false);
        InMemoryModelSecretStore secrets = new();
        secrets.SetSecret(provider.Id, "test-key");
        using FakeClaudeSseHandler handler = new();
        ChatClientFactory chatFactory = new(secrets, new FakeHttpClientFactory(handler));
        PeonyAgentFactory factory = new(this._store, chatFactory, this._fileGuard, this._approvalBroker, this._skillScanner);
        IAgentAdapter builtin = new PeonyAgentAdapter(this._store, chatFactory, this._fileGuard, this._approvalBroker, this._skillScanner);
        AgentResolver resolver = new(this._store, new AgentRegistry([builtin]), factory);
        TaskExecutionCoordinator coordinator = new(this._store, this._store);
        TaskService service = new(this._store, this._store, this._store, resolver, this._store, coordinator, this._fileGuard);
        ScheduleExecutor executor = new(this._store, resolver, this._store, this._store, this._store);
        ScheduleDefinition schedule = new("custom-schedule", "Custom", "Daily 09:00", definition.Id,
            folder.Id, "Scheduled prompt", true, null, DateTimeOffset.UtcNow);
        await this._store.UpsertScheduleAsync(schedule).ConfigureAwait(false);
        using CancellationTokenSource timeout = new(TimeSpan.FromSeconds(20));

        // Act
        OperationResult<TaskRecord> created = await service.CreateAsync(folder.Id, "First prompt", agentId.ToUpperInvariant(),
            AgentExecutionMode.PlanOnly, null, "override-model", null, timeout.Token).ConfigureAwait(false);
        Assert.IsNotNull(created.Value);
        await WaitForCompletionAsync(created.Value.Id, 0).ConfigureAwait(false);
        IReadOnlyList<TaskEventRecord> firstEvents = await this._store.ListTaskEventsAsync(created.Value.Id, 0, timeout.Token).ConfigureAwait(false);
        await service.SendMessageAsync(created.Value.Id, "Follow-up prompt", null, timeout.Token).ConfigureAwait(false);
        await WaitForCompletionAsync(created.Value.Id, firstEvents[^1].Seq).ConfigureAwait(false);
        ScheduleRunRecord scheduled = await executor.ExecuteAsync(schedule, timeout.Token).ConfigureAwait(false);

        // Assert
        Assert.AreEqual(agentId.ToUpperInvariant(), created.Value.AgentId);
        if (agentId == "peony-agent")
        {
            (IAgentAdapter? fallback, _, _) = await resolver.ResolveAsync("unknown", timeout.Token).ConfigureAwait(false);
            Assert.IsNotNull(fallback);
            Assert.AreEqual("peony", fallback.Descriptor.Id);
            Assert.AreNotSame(builtin, fallback);
        }
        else
        {
            await Assert.ThrowsAsync<InvalidOperationException>(() => resolver.ResolveAsync("unknown", timeout.Token)).ConfigureAwait(false);
        }
        Assert.AreEqual("success", scheduled.Status);
        Assert.HasCount(3, handler.CapturedBodies);
        for (int index = 0; index < handler.CapturedBodies.Count; index++)
        {
            using JsonDocument payload = JsonDocument.Parse(handler.CapturedBodies[index]);
            Assert.AreEqual(index == 0 ? "override-model" : "custom-model", payload.RootElement.GetProperty("model").GetString());
            StringAssert.Contains(handler.CapturedBodies[index], "custom-business-instruction");
        }

        async Task WaitForCompletionAsync(Guid taskId, long afterSeq)
        {
            await foreach (TaskEventRecord record in coordinator.SubscribeAsync(taskId, afterSeq, timeout.Token).ConfigureAwait(false))
            {
                Assert.AreNotEqual("RunFailedEvent", record.EventType, record.PayloadJson);
                if (record.EventType == "RunCompletedEvent")
                {
                    break;
                }
            }

            while ((await this._store.GetTaskAsync(taskId, timeout.Token).ConfigureAwait(false))?.Status != "completed")
            {
                await Task.Delay(10, timeout.Token).ConfigureAwait(false);
            }
        }
    }

    [TestMethod]
    public async Task PeonyFolderTools_RequiresApprovalInAskBeforeEditAndWritesFileWithBackupAsync()
    {
        // Arrange
        string workDir = Path.Combine(this._tempDir, "work");
        Directory.CreateDirectory(workDir);
        FolderInfo folder = await this._store.UpsertFolderAsync(workDir, "Work").ConfigureAwait(false);
        TaskRecord task = await this._store.CreateTaskAsync(folder.Id, "Write summary", "peony", AgentExecutionMode.AskBeforeEdit, "running").ConfigureAwait(false);

        List<AgentRunEvent> emitted = [];
        AgentRunRequest request = new(task.Id, workDir, "Write report", AgentExecutionMode.AskBeforeEdit);
        PeonyFolderTools folderTools = new(request, this._fileGuard, this._approvalBroker, evt =>
        {
            emitted.Add(evt);
            if (evt is ApprovalRequiredEvent approval)
            {
                this._approvalBroker.SubmitDecision(approval.ApprovalId, new ApprovalDecision(ApprovalAction.AllowOnce));
            }
        });

        AIFunction writeTool = folderTools.CreateTools().OfType<AIFunction>().Single(static f => f.Name == "write_text_file");

        // Act
        object? result = await writeTool.InvokeAsync(new AIFunctionArguments
        {
            ["relativePath"] = "summary.md",
            ["content"] = "# Q4 Summary",
        }).ConfigureAwait(false);

        // Assert
        Assert.IsNotNull(result);
        Assert.IsTrue(File.Exists(Path.Combine(workDir, "summary.md")));
        Assert.AreEqual("# Q4 Summary", await File.ReadAllTextAsync(Path.Combine(workDir, "summary.md")).ConfigureAwait(false));
        Assert.IsTrue(emitted.OfType<ApprovalRequiredEvent>().Any());
        Assert.IsTrue(emitted.OfType<FileChangedEvent>().Any());
        Assert.IsTrue(emitted.OfType<ArtifactProducedEvent>().Any());
    }

    [TestMethod]
    public async Task PeonyFolderTools_DeniesWriteInPlanOnlyModeAsync()
    {
        // Arrange
        string workDir = Path.Combine(this._tempDir, "plan-work");
        Directory.CreateDirectory(workDir);
        AgentRunRequest request = new(Guid.CreateVersion7(), workDir, "Analyze only", AgentExecutionMode.PlanOnly);
        List<AgentRunEvent> emitted = [];
        PeonyFolderTools folderTools = new(request, this._fileGuard, this._approvalBroker, emitted.Add);
        AIFunction writeTool = folderTools.CreateTools().OfType<AIFunction>().Single(static f => f.Name == "write_text_file");

        // Act
        object? result = await writeTool.InvokeAsync(new AIFunctionArguments
        {
            ["relativePath"] = "blocked.md",
            ["content"] = "should not exist",
        }).ConfigureAwait(false);

        // Assert
        Assert.IsFalse(File.Exists(Path.Combine(workDir, "blocked.md")));
        Assert.IsTrue(result?.ToString()?.Contains("PlanOnly", StringComparison.OrdinalIgnoreCase) == true);
        Assert.IsFalse(emitted.OfType<ApprovalRequiredEvent>().Any());
    }

    [TestMethod]
    public void ChatClientFactory_CreatesOpenAICompatibleClientWithoutApiKey()
    {
        // Arrange
        InMemoryModelSecretStore secrets = new();
        using FakeClaudeSseHandler handler = new();
        ChatClientFactory factory = new(secrets, new FakeHttpClientFactory(handler));
        ModelProviderConfig ollamaConfig = new(
            "ollama-local",
            "Local Ollama",
            ModelProviderType.OpenAICompatible,
            "http://127.0.0.1:11434/v1",
            "qwen3:latest",
            true,
            DateTimeOffset.UtcNow);

        // Act
        using Microsoft.Extensions.AI.IChatClient client = factory.CreateClient(ollamaConfig);

        // Assert
        Assert.IsNotNull(client);
    }

    [TestMethod]
    public async Task ChatClientFactory_KeepsCompatibleHarnessOnChatCompletionsAsync()
    {
        // Arrange
        ModelProviderConfig provider = new("compatible-harness", "Compatible", ModelProviderType.OpenAICompatible,
            "https://compatible.example/v1", "local-model", true, DateTimeOffset.UtcNow);
        using FakeAzureHandler handler = new();
        ChatClientFactory factory = new(new InMemoryModelSecretStore(), new FakeHttpClientFactory(handler));

        // Act
        using IChatClient client = factory.CreateClient(provider, useResponses: true);
        ChatResponse response = await client.GetResponseAsync("Hello").ConfigureAwait(false);

        // Assert
        Assert.AreEqual("OK", response.Text);
        Assert.AreEqual(1, handler.Requests.Count);
        Assert.AreEqual("/v1/chat/completions", handler.Requests[0].Path);
        Assert.AreEqual("local-model", handler.Requests[0].Model);
    }

    [TestMethod]
    public async Task ExternalAgentEnvironmentResolver_RoutesClaudeMessagesDirectAndOpenAIThroughLocalBridgeAsync()
    {
        // Arrange
        ModelProviderConfig anthropicCompatible = new(
            "glm-anthropic",
            "GLM Anthropic Endpoint",
            ModelProviderType.ClaudeMessages,
            "https://open.bigmodel.cn/api/anthropic/v1/messages",
            "glm-4.5",
            true,
            DateTimeOffset.UtcNow);
        ModelProviderConfig openAICompatible = new(
            "deepseek-openai",
            "DeepSeek OpenAI",
            ModelProviderType.OpenAICompatible,
            "https://api.deepseek.com/v1",
            "deepseek-chat",
            false,
            DateTimeOffset.UtcNow);
        await this._store.UpsertModelProviderAsync(anthropicCompatible).ConfigureAwait(false);
        await this._store.UpsertModelProviderAsync(openAICompatible).ConfigureAwait(false);

        InMemoryModelSecretStore secrets = new();
        secrets.SetSecret(anthropicCompatible.Id, "sk-glm-direct");
        HostRuntimeEndpoint hostEndpoint = new("http://127.0.0.1:7845", "host-secret-token");
        ExternalAgentEnvironmentResolver resolver = new(this._store, secrets, hostEndpoint);

        AgentRunRequest directReq = new(
            Guid.CreateVersion7(),
            this._tempDir,
            "Hello",
            AgentExecutionMode.AskBeforeEdit,
            ModelProviderId: anthropicCompatible.Id);
        AgentRunRequest bridgedReq = new(
            Guid.CreateVersion7(),
            this._tempDir,
            "Hello",
            AgentExecutionMode.AskBeforeEdit,
            ModelProviderId: openAICompatible.Id,
            ModelId: "deepseek-reasoner");

        // Act
        IReadOnlyDictionary<string, string>? directEnv = await resolver.ResolveAsync("claude-code", directReq).ConfigureAwait(false);
        IReadOnlyDictionary<string, string>? bridgedEnv = await resolver.ResolveAsync("claude-code", bridgedReq).ConfigureAwait(false);
        IReadOnlyList<string> claudeArgs = ClaudeCodeAgentAdapter.BuildArguments(bridgedReq);

        // Assert — Scheme A (Direct Anthropic-compatible)
        Assert.IsNotNull(directEnv);
        Assert.AreEqual("https://open.bigmodel.cn/api/anthropic", directEnv["ANTHROPIC_BASE_URL"]);
        Assert.AreEqual("sk-glm-direct", directEnv["ANTHROPIC_API_KEY"]);
        Assert.AreEqual("glm-4.5", directEnv["ANTHROPIC_MODEL"]);

        // Assert — Scheme B (Local OpenAI-to-Anthropic bridge)
        Assert.IsNotNull(bridgedEnv);
        Assert.AreEqual("http://127.0.0.1:7845/compat/anthropic/deepseek-openai", bridgedEnv["ANTHROPIC_BASE_URL"]);
        Assert.AreEqual("host-secret-token", bridgedEnv["ANTHROPIC_API_KEY"]);
        Assert.AreEqual("deepseek-reasoner", bridgedEnv["ANTHROPIC_MODEL"]);
        CollectionAssert.Contains(claudeArgs.ToList(), "--model");
        CollectionAssert.Contains(claudeArgs.ToList(), "deepseek-reasoner");
    }

    [TestMethod]
    public void AnthropicMessagesBridge_TranslatesSystemToolsAndToolResults()
    {
        // Arrange
        const string RequestJson = """
            {
              "model": "gpt-4o",
              "max_tokens": 1024,
              "stream": true,
              "system": [{"type":"text","text":"You are Claude Code."}],
              "tools": [
                {
                  "name": "read_file",
                  "description": "Read a file",
                  "input_schema": {"type":"object","properties":{"path":{"type":"string"}},"required":["path"]}
                }
              ],
              "messages": [
                {"role":"user","content":"Check README"},
                {
                  "role":"assistant",
                  "content":[
                    {"type":"tool_use","id":"toolu_1","name":"read_file","input":{"path":"README.md"}}
                  ]
                },
                {
                  "role":"user",
                  "content":[
                    {"type":"tool_result","tool_use_id":"toolu_1","content":"# Peony AI"},
                    {"type":"text","text":"Now summarize."}
                  ]
                }
              ]
            }
            """;

        using JsonDocument doc = JsonDocument.Parse(RequestJson);

        // Act
        AnthropicMessagesBridge.TranslatedRequest translated = AnthropicMessagesBridge.TranslateRequest(doc.RootElement, "fallback-model");

        // Assert
        Assert.AreEqual("gpt-4o", translated.RequestedModel);
        Assert.IsTrue(translated.Stream);
        Assert.AreEqual(1024, translated.Options.MaxOutputTokens);
        Assert.IsNotNull(translated.Options.Tools);
        Assert.AreEqual(1, translated.Options.Tools.Count);
        Assert.AreEqual("read_file", translated.Options.Tools[0].Name);

        Assert.AreEqual(5, translated.Messages.Count);
        Assert.AreEqual(ChatRole.System, translated.Messages[0].Role);
        Assert.AreEqual(ChatRole.User, translated.Messages[1].Role);
        Assert.AreEqual(ChatRole.Assistant, translated.Messages[2].Role);
        Assert.IsTrue(translated.Messages[2].Contents.OfType<FunctionCallContent>().Any(static c => c.CallId == "toolu_1" && c.Name == "read_file"));
        Assert.AreEqual(ChatRole.Tool, translated.Messages[3].Role);
        Assert.IsTrue(translated.Messages[3].Contents.OfType<FunctionResultContent>().Any(static r => r.CallId == "toolu_1"));
        Assert.AreEqual(ChatRole.User, translated.Messages[4].Role);
    }

    [TestMethod]
    public async Task AnthropicMessagesBridge_StreamsAnthropicSseFromChatClientAsync()
    {
        // Arrange
        ModelProviderConfig provider = new(
            "claude-bridge-test",
            "Bridge Test",
            ModelProviderType.ClaudeMessages,
            "https://api.anthropic.com",
            "claude-sonnet-4-5",
            true,
            DateTimeOffset.UtcNow);
        await this._store.UpsertModelProviderAsync(provider).ConfigureAwait(false);

        InMemoryModelSecretStore secrets = new();
        secrets.SetSecret(provider.Id, "sk-ant-bridge-key");

        using FakeClaudeSseHandler handler = new();
        ChatClientFactory factory = new(secrets, new FakeHttpClientFactory(handler));
        AnthropicMessagesBridge bridge = new(this._store, factory);

        DefaultHttpContext httpContext = new();
        byte[] bodyBytes = Encoding.UTF8.GetBytes("""{"model":"claude-sonnet-4-5","stream":true,"messages":[{"role":"user","content":"Hi"}]}""");
        using MemoryStream requestStream = new(bodyBytes);
        using MemoryStream responseStream = new();
        httpContext.Request.Body = requestStream;
        httpContext.Response.Body = responseStream;

        // Act
        await bridge.HandleMessagesAsync(provider.Id, httpContext).ConfigureAwait(false);

        responseStream.Position = 0;
        using StreamReader reader = new(responseStream, Encoding.UTF8, leaveOpen: true);
        string sseOutput = await reader.ReadToEndAsync().ConfigureAwait(false);

        // Assert
        Assert.AreEqual(StatusCodes.Status200OK, httpContext.Response.StatusCode);
        Assert.IsTrue(sseOutput.Contains("event: message_start", StringComparison.Ordinal));
        Assert.IsTrue(sseOutput.Contains("event: content_block_delta", StringComparison.Ordinal));
        Assert.IsTrue(sseOutput.Contains("Hello from ", StringComparison.Ordinal));
        Assert.IsTrue(sseOutput.Contains("Peony MAF!", StringComparison.Ordinal));
        Assert.IsTrue(sseOutput.Contains("event: message_stop", StringComparison.Ordinal));
    }

    [TestMethod]
    public async Task AzureApiKey_UsesResponsesRouteAndRotatedCredentialAsync()
    {
        // Arrange
        ModelProviderConfig provider = new("azure-key", "Azure", ModelProviderType.AzureOpenAI,
            "https://resource.openai.azure.com", "deployment-a", true, DateTimeOffset.UtcNow);
        InMemoryModelSecretStore secrets = new();
        secrets.SetSecret(provider.Id, "test-key-one");
        using FakeAzureHandler handler = new();
        ChatClientFactory factory = new(secrets, new FakeHttpClientFactory(handler));

        // Act
        using (IChatClient first = factory.CreateClient(provider))
        {
            ChatResponse response = await first.GetResponseAsync("Hello").ConfigureAwait(false);
            Assert.AreEqual("OK", response.Text);
        }

        secrets.SetSecret(provider.Id, "test-key-two");
        using (IChatClient second = factory.CreateClient(provider, "deployment-b"))
        {
            await second.GetResponseAsync("Hello").ConfigureAwait(false);
        }

        // Assert
        Assert.AreEqual(2, handler.Requests.Count);
        Assert.AreEqual("/openai/v1/responses", handler.Requests[0].Path);
        Assert.AreEqual("/openai/v1/responses", handler.Requests[1].Path);
        Assert.AreEqual("deployment-a", handler.Requests[0].Model);
        Assert.AreEqual("deployment-b", handler.Requests[1].Model);
        Assert.AreEqual("test-key-one", handler.Requests[0].Key);
        Assert.AreEqual("test-key-two", handler.Requests[1].Key);
        Assert.IsTrue(handler.Requests.All(static request => !request.HasApiVersion && request.HasBearer));
    }

    [TestMethod]
    [DataRow(ModelProviderType.AzureOpenAI, AgentExecutionMode.PlanOnly, false)]
    [DataRow(ModelProviderType.OpenAIChatCompletion, AgentExecutionMode.PlanOnly, false)]
    [DataRow(ModelProviderType.AzureOpenAI, AgentExecutionMode.PlanOnly, true)]
    [DataRow(ModelProviderType.AzureOpenAI, AgentExecutionMode.AskBeforeEdit, true)]
    public async Task PeonyHarness_UsesResponsesToolLoopAndPreservesFileGuardsAsync(
        ModelProviderType providerType, AgentExecutionMode executionMode, bool writesFile)
    {
        // Arrange
        ModelProviderConfig provider = new("harness-test", "Harness", providerType,
            providerType == ModelProviderType.AzureOpenAI ? "https://resource.openai.azure.com" : "https://api.openai.com/v1",
            "gpt-6.2-sol", true, DateTimeOffset.UtcNow);
        await this._store.UpsertModelProviderAsync(provider).ConfigureAwait(false);
        FolderInfo folder = await this._store.UpsertFolderAsync(this._tempDir, "Harness work").ConfigureAwait(false);
        TaskRecord task = await this._store.CreateTaskAsync(folder.Id, "Tool loop", "peony", executionMode, "running").ConfigureAwait(false);
        await File.WriteAllTextAsync(Path.Combine(this._tempDir, "input.txt"), "Peony guarded file content").ConfigureAwait(false);
        InMemoryModelSecretStore secrets = new();
        secrets.SetSecret(provider.Id, "test-harness-key");
        using FakeAzureHandler handler = new(writesFile ? "write_text_file" : "read_text_file",
            writesFile ? "{\"relativePath\":\"output.txt\",\"content\":\"Harness output\"}" : "{\"relativePath\":\"input.txt\"}");
        ChatClientFactory factory = new(secrets, new FakeHttpClientFactory(handler));
        PeonyAgentAdapter adapter = new(this._store, factory, this._fileGuard, this._approvalBroker, this._skillScanner);
        AgentRunRequest request = new(task.Id, this._tempDir, "Use the file tool and report the result.", executionMode,
            ModelProviderId: provider.Id);

        // Act
        List<AgentRunEvent> events = [];
        await foreach (AgentRunEvent evt in adapter.RunAsync(request).ConfigureAwait(false))
        {
            events.Add(evt);
            if (evt is ApprovalRequiredEvent approval)
            {
                this._approvalBroker.SubmitDecision(approval.ApprovalId, new ApprovalDecision(ApprovalAction.AllowOnce));
            }
        }

        // Assert
        Assert.IsFalse(events.OfType<RunFailedEvent>().Any(), string.Join("; ", events.OfType<RunFailedEvent>().Select(static failed => failed.Message)));
        Assert.IsTrue(events.OfType<RunCompletedEvent>().Any());
        Assert.AreEqual("Harness completed.", string.Concat(events.OfType<TextDeltaEvent>().Select(static delta => delta.Delta)));
        Assert.AreEqual(2, handler.Requests.Count);
        string expectedPath = providerType == ModelProviderType.AzureOpenAI ? "/openai/v1/responses" : "/v1/responses";
        Assert.IsTrue(handler.Requests.All(captured => captured.Path == expectedPath && captured.Model == "gpt-6.2-sol"));
        using JsonDocument firstBody = JsonDocument.Parse(handler.Requests[0].Body);
        Assert.IsTrue(firstBody.RootElement.GetProperty("tools").EnumerateArray().Any(static tool => tool.GetProperty("name").GetString() == "read_text_file"));
        using JsonDocument secondBody = JsonDocument.Parse(handler.Requests[1].Body);
        JsonElement result = secondBody.RootElement.GetProperty("input").EnumerateArray()
            .Single(static item => item.GetProperty("type").GetString() == "function_call_output");
        Assert.AreEqual("call-file", result.GetProperty("call_id").GetString());
        string output = result.GetProperty("output").ToString();
        if (!writesFile)
        {
            Assert.Contains("Peony guarded file content", output);
        }
        else if (executionMode == AgentExecutionMode.PlanOnly)
        {
            Assert.Contains("PlanOnly", output);
            Assert.IsFalse(File.Exists(Path.Combine(this._tempDir, "output.txt")));
            Assert.IsFalse(events.OfType<ApprovalRequiredEvent>().Any());
        }
        else
        {
            Assert.Contains("Successfully wrote", output);
            Assert.IsTrue(events.OfType<ApprovalRequiredEvent>().Any());
            Assert.IsTrue(events.OfType<FileChangedEvent>().Any());
            Assert.AreEqual("Harness output", await File.ReadAllTextAsync(Path.Combine(this._tempDir, "output.txt")).ConfigureAwait(false));
        }
    }

    [TestMethod]
    public void AzureAuthentication_IsExplicitAndRejectsUnsupportedConfiguration()
    {
        // Arrange
        ModelProviderConfig provider = new("azure-auth", "Azure", ModelProviderType.AzureOpenAI,
            "https://resource.openai.azure.com", "deployment", true, DateTimeOffset.UtcNow);
        InMemoryModelSecretStore secrets = new();
        using FakeAzureHandler handler = new();
        ChatClientFactory factory = new(secrets, new FakeHttpClientFactory(handler));
        ModelProviderConfig clientSecret = provider with
        {
            AuthenticationMethod = ModelAuthenticationMethod.ClientSecret,
            TenantId = "11111111-1111-1111-1111-111111111111",
            ClientId = "22222222-2222-2222-2222-222222222222",
        };

        // Act
        using IChatClient cli = factory.CreateClient(provider with
        {
            AuthenticationMethod = ModelAuthenticationMethod.AzureCli,
            TenantId = "11111111-1111-1111-1111-111111111111",
            SubscriptionId = "33333333-3333-3333-3333-333333333333",
        });
        Assert.ThrowsExactly<InvalidOperationException>(() => factory.CreateClient(provider));
        Assert.ThrowsExactly<InvalidOperationException>(() => factory.CreateClient(clientSecret));
        secrets.SetSecret(provider.Id, "test-client-secret");
        using IChatClient entra = factory.CreateClient(clientSecret);

        // Assert
        Assert.IsNotNull(cli);
        Assert.IsNotNull(entra);
        Assert.AreEqual(0, handler.Requests.Count);
        ModelProviderConfig[] invalid =
        [
            provider with { AuthenticationMethod = (ModelAuthenticationMethod)3 },
            provider with { BaseUrl = "http://resource.openai.azure.com" },
            provider with { BaseUrl = "https://resource.openai.azure.com/openai/deployments/name" },
            provider with { BaseUrl = "https://resource.openai.azure.com?api-key=not-allowed" },
            clientSecret with { ClientId = null },
            clientSecret with { SubscriptionId = "33333333-3333-3333-3333-333333333333" },
            provider with { AuthenticationMethod = ModelAuthenticationMethod.AzureCli, SubscriptionId = "invalid" },
            provider with { Type = ModelProviderType.OpenAICompatible, AuthenticationMethod = ModelAuthenticationMethod.AzureCli },
        ];
        foreach (ModelProviderConfig config in invalid)
        {
            Assert.ThrowsExactly<ArgumentException>(() => ChatClientFactory.ValidateConfiguration(config));
        }
    }

    [TestMethod]
    public async Task PeonyHarness_LiveAzureCliReadsTemporaryFileAsync()
    {
        // Arrange
        if (Environment.GetEnvironmentVariable("PEONYAI_E2E_AZURE_CLI") != "1")
        {
            Assert.Inconclusive("Set PEONYAI_E2E_AZURE_CLI=1 and Azure endpoint/deployment/tenant/subscription metadata to run live inference.");
        }

        ModelProviderConfig provider = new("live-harness", "Live Azure Harness", ModelProviderType.AzureOpenAI,
            Environment.GetEnvironmentVariable("PEONYAI_E2E_AZURE_ENDPOINT"),
            Environment.GetEnvironmentVariable("PEONYAI_E2E_AZURE_DEPLOYMENT")!, true, DateTimeOffset.UtcNow)
        {
            AuthenticationMethod = ModelAuthenticationMethod.AzureCli,
            TenantId = Environment.GetEnvironmentVariable("PEONYAI_E2E_AZURE_TENANT"),
            SubscriptionId = Environment.GetEnvironmentVariable("PEONYAI_E2E_AZURE_SUBSCRIPTION"),
        };
        await this._store.UpsertModelProviderAsync(provider).ConfigureAwait(false);
        string proof = $"peony-harness-proof-{Guid.NewGuid():N}";
        await File.WriteAllTextAsync(Path.Combine(this._tempDir, "harness-proof.txt"), proof).ConfigureAwait(false);
        using HttpClientHandler handler = new();
        ChatClientFactory factory = new(new InMemoryModelSecretStore(), new FakeHttpClientFactory(handler));
        PeonyAgentAdapter adapter = new(this._store, factory, this._fileGuard, this._approvalBroker, this._skillScanner);
        AgentRunRequest request = new(Guid.CreateVersion7(), this._tempDir,
            "Read harness-proof.txt using read_text_file and return its exact content. Do not modify any files.",
            AgentExecutionMode.PlanOnly, ModelProviderId: provider.Id);
        using CancellationTokenSource timeout = new(TimeSpan.FromMinutes(2));

        // Act
        List<AgentRunEvent> events = [];
        await foreach (AgentRunEvent evt in adapter.RunAsync(request, timeout.Token).ConfigureAwait(false))
        {
            events.Add(evt);
        }

        // Assert
        Assert.IsFalse(events.OfType<RunFailedEvent>().Any(), string.Join("; ", events.OfType<RunFailedEvent>().Select(static failed => failed.Message)));
        Assert.IsTrue(events.OfType<RunCompletedEvent>().Any());
        Assert.Contains(proof, string.Concat(events.OfType<TextDeltaEvent>().Select(static delta => delta.Delta)));
        Assert.IsFalse(events.OfType<FileChangedEvent>().Any());
    }

    [TestMethod]
    public async Task AzureProvider_AuthenticationSwitchClearsSecretAndUsesLocalBridgeAsync()
    {
        // Arrange
        ModelProviderConfig provider = new("azure-service", "Azure", ModelProviderType.AzureOpenAI,
            "https://resource.openai.azure.com", "deployment", true, DateTimeOffset.UtcNow);
        InMemoryModelSecretStore secrets = new();
        using FakeAzureHandler handler = new();
        ChatClientFactory factory = new(secrets, new FakeHttpClientFactory(handler));
        ModelProviderService service = new(this._store, secrets, factory);
        await service.CreateAsync(provider, CancellationToken.None).ConfigureAwait(false);
        service.SetSecret(provider.Id, "test-old-api-key");

        // Act
        ModelProviderConfig saved = await service.UpdateAsync(provider.Id,
            provider with { AuthenticationMethod = ModelAuthenticationMethod.AzureCli }, CancellationToken.None).ConfigureAwait(false);
        ExternalAgentEnvironmentResolver resolver = new(this._store, secrets, new HostRuntimeEndpoint("http://127.0.0.1:7845", "host-test-token"));
        IReadOnlyDictionary<string, string>? environment = await resolver.ResolveAsync("claude-code",
            new AgentRunRequest(Guid.CreateVersion7(), this._tempDir, "Hello", AgentExecutionMode.PlanOnly, ModelProviderId: provider.Id)).ConfigureAwait(false);

        // Assert
        Assert.AreEqual(ModelAuthenticationMethod.AzureCli, saved.AuthenticationMethod);
        Assert.IsFalse(secrets.HasSecret(provider.Id));
        Assert.IsNotNull(environment);
        Assert.AreEqual("http://127.0.0.1:7845/compat/anthropic/azure-service", environment["ANTHROPIC_BASE_URL"]);
        Assert.AreEqual("host-test-token", environment["ANTHROPIC_API_KEY"]);
        Assert.IsFalse(environment.Values.Contains("test-old-api-key"));
    }

    private sealed class FakeAzureHandler(string? toolName = null, string? toolArguments = null) : HttpMessageHandler
    {
        public List<(string Path, string? Key, bool HasApiVersion, bool HasBearer, string? Model, string Body)> Requests { get; } = [];

        protected override async Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken cancellationToken)
        {
            string body = await request.Content!.ReadAsStringAsync(cancellationToken).ConfigureAwait(false);
            using JsonDocument document = JsonDocument.Parse(body);
            this.Requests.Add((request.RequestUri!.AbsolutePath,
                request.Headers.Authorization?.Parameter,
                request.RequestUri.Query.Contains("api-version=", StringComparison.Ordinal),
                request.Headers.Authorization is not null, document.RootElement.GetProperty("model").GetString(), body));
            if (toolName is not null)
            {
                Assert.IsTrue(this.Requests.Count <= 2, "Unexpected additional model call.");
                bool callsTool = this.Requests.Count == 1;
                object item = callsTool
                    ? new { type = "function_call", id = "fc-file", call_id = "call-file", name = toolName, arguments = toolArguments, status = "completed" }
                    : new { type = "message", id = "msg-file", role = "assistant", status = "completed", content = new[] { new { type = "output_text", text = "Harness completed.", annotations = Array.Empty<object>() } } };
                object response = new { id = "resp-file", @object = "response", created_at = 1700000000, model = "gpt-6.2-sol", status = "completed", output = new[] { item } };
                StringBuilder sse = new();
                AppendEvent("response.created", new { type = "response.created", response = new { id = "resp-file", @object = "response", created_at = 1700000000, model = "gpt-6.2-sol", status = "in_progress", output = Array.Empty<object>() } });
                AppendEvent("response.output_item.added", new { type = "response.output_item.added", output_index = 0, item });
                if (callsTool)
                {
                    AppendEvent("response.function_call_arguments.delta", new { type = "response.function_call_arguments.delta", item_id = "fc-file", output_index = 0, delta = toolArguments });
                    AppendEvent("response.function_call_arguments.done", new { type = "response.function_call_arguments.done", item_id = "fc-file", output_index = 0, arguments = toolArguments });
                }
                else
                {
                    AppendEvent("response.output_text.delta", new { type = "response.output_text.delta", item_id = "msg-file", output_index = 0, content_index = 0, delta = "Harness completed." });
                    AppendEvent("response.output_text.done", new { type = "response.output_text.done", item_id = "msg-file", output_index = 0, content_index = 0, text = "Harness completed." });
                }

                AppendEvent("response.output_item.done", new { type = "response.output_item.done", output_index = 0, item });
                AppendEvent("response.completed", new { type = "response.completed", response });
                return new HttpResponseMessage(HttpStatusCode.OK) { Content = new StringContent(sse.ToString(), Encoding.UTF8, "text/event-stream") };

                void AppendEvent(string eventName, object payload) => sse.Append("event: ").Append(eventName)
                    .Append("\ndata: ").Append(JsonSerializer.Serialize(payload)).Append("\n\n");
            }

            return new HttpResponseMessage(HttpStatusCode.OK)
            {
                Content = new StringContent(request.RequestUri.AbsolutePath.EndsWith("/chat/completions", StringComparison.Ordinal) ? """
                    {"id":"chat-test","object":"chat.completion","created":1700000000,"model":"local-model","choices":[{"index":0,"message":{"role":"assistant","content":"OK"},"finish_reason":"stop"}]}
                    """ : """
                    {"id":"resp-test","object":"response","created_at":1700000000,"model":"deployment","status":"completed","output":[{"type":"message","id":"msg-test","role":"assistant","status":"completed","content":[{"type":"output_text","text":"OK","annotations":[]}]}],"usage":{"input_tokens":1,"output_tokens":1,"total_tokens":2}}
                    """, Encoding.UTF8, "application/json"),
            };
        }
    }

    private sealed class FakeHttpClientFactory(HttpMessageHandler handler) : IHttpClientFactory
    {
        public HttpClient CreateClient(string name) => new(handler, disposeHandler: false);
    }

    private sealed class FakeClaudeSseHandler : HttpMessageHandler
    {
        public string? CapturedApiKey { get; private set; }

        public string? CapturedAnthropicVersion { get; private set; }

        public List<string> CapturedBodies { get; } = [];

        protected override async Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken cancellationToken)
        {
            this.CapturedBodies.Add(await request.Content!.ReadAsStringAsync(cancellationToken).ConfigureAwait(false));
            this.CapturedApiKey = request.Headers.Authorization?.Scheme.Equals("Bearer", StringComparison.OrdinalIgnoreCase) == true
                ? request.Headers.Authorization.Parameter
                : request.Headers.TryGetValues("x-api-key", out IEnumerable<string>? keys) ? keys.FirstOrDefault() : null;
            this.CapturedAnthropicVersion = request.Headers.TryGetValues("anthropic-version", out IEnumerable<string>? versions) ? versions.FirstOrDefault() : null;

            const string SsePayload = """
                event: content_block_delta
                data: {"type":"content_block_delta","index":0,"delta":{"type":"text_delta","text":"Hello from "}}

                event: content_block_delta
                data: {"type":"content_block_delta","index":0,"delta":{"type":"text_delta","text":"Peony MAF!"}}

                event: message_stop
                data: {"type":"message_stop"}

                """;

            HttpResponseMessage response = new(HttpStatusCode.OK)
            {
                Content = new StringContent(SsePayload, Encoding.UTF8, "text/event-stream"),
            };
            return response;
        }
    }
}
