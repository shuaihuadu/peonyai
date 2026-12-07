// Copyright (c) ShuaiHua Du. All rights reserved.

using System.Net;
using System.Text;
using System.Text.Json;
using Microsoft.AspNetCore.Http;
using Microsoft.Extensions.AI;
using PeonyAI.Abstractions.Agents;
using PeonyAI.Abstractions.Approvals;
using PeonyAI.Abstractions.Folders;
using PeonyAI.Abstractions.Models;
using PeonyAI.Agents;
using PeonyAI.Approvals;
using PeonyAI.ClaudeCode;
using PeonyAI.Extensions;
using PeonyAI.Models;
using PeonyAI.Storage;
using PeonyAI.Tools;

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
        this._skillScanner = new SkillDirectoryScanner(this._store);
    }

    [TestCleanup]
    public void Cleanup()
    {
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
        PeonyBuiltInAgentAdapter adapter = new(this._store, factory, this._fileGuard, this._approvalBroker, this._skillScanner);
        AgentRunRequest request = new(Guid.CreateVersion7(), this._tempDir, "Hello", ExecutionMode.PlanOnly);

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
            ModelProviderKind.ClaudeMessages,
            "https://api.anthropic.com",
            "claude-sonnet-4-5",
            true,
            DateTimeOffset.UtcNow);
        await this._store.UpsertModelProviderAsync(claudeConfig).ConfigureAwait(false);

        InMemoryModelSecretStore secrets = new();
        secrets.SetSecret(claudeConfig.Id, "sk-ant-test-key");

        using FakeClaudeSseHandler handler = new();
        ChatClientFactory factory = new(secrets, new FakeHttpClientFactory(handler));
        PeonyBuiltInAgentAdapter adapter = new(this._store, factory, this._fileGuard, this._approvalBroker, this._skillScanner);
        AgentRunRequest request = new(
            Guid.CreateVersion7(),
            this._tempDir,
            "Summarize this folder",
            ExecutionMode.PlanOnly,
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
    public async Task PeonyFolderTools_RequiresApprovalInAskBeforeEditAndWritesFileWithBackupAsync()
    {
        // Arrange
        string workDir = Path.Combine(this._tempDir, "work");
        Directory.CreateDirectory(workDir);
        FolderInfo folder = await this._store.UpsertFolderAsync(workDir, "Work").ConfigureAwait(false);
        TaskRecord task = await this._store.CreateTaskAsync(folder.Id, "Write summary", "peony", ExecutionMode.AskBeforeEdit).ConfigureAwait(false);

        List<AgentRunEvent> emitted = [];
        AgentRunRequest request = new(task.Id, workDir, "Write report", ExecutionMode.AskBeforeEdit);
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
        AgentRunRequest request = new(Guid.CreateVersion7(), workDir, "Analyze only", ExecutionMode.PlanOnly);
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
            ModelProviderKind.OpenAICompatible,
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
    public async Task ExternalAgentEnvironmentResolver_RoutesClaudeMessagesDirectAndOpenAIThroughLocalBridgeAsync()
    {
        // Arrange
        ModelProviderConfig anthropicCompatible = new(
            "glm-anthropic",
            "GLM Anthropic Endpoint",
            ModelProviderKind.ClaudeMessages,
            "https://open.bigmodel.cn/api/anthropic/v1/messages",
            "glm-4.5",
            true,
            DateTimeOffset.UtcNow);
        ModelProviderConfig openAICompatible = new(
            "deepseek-openai",
            "DeepSeek OpenAI",
            ModelProviderKind.OpenAICompatible,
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
            ExecutionMode.AskBeforeEdit,
            ModelProviderId: anthropicCompatible.Id);
        AgentRunRequest bridgedReq = new(
            Guid.CreateVersion7(),
            this._tempDir,
            "Hello",
            ExecutionMode.AskBeforeEdit,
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
            ModelProviderKind.ClaudeMessages,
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

    private sealed class FakeHttpClientFactory(HttpMessageHandler handler) : IHttpClientFactory
    {
        public HttpClient CreateClient(string name) => new(handler, disposeHandler: false);
    }

    private sealed class FakeClaudeSseHandler : HttpMessageHandler
    {
        public string? CapturedApiKey { get; private set; }

        public string? CapturedAnthropicVersion { get; private set; }

        protected override Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken cancellationToken)
        {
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
            return Task.FromResult(response);
        }
    }
}
