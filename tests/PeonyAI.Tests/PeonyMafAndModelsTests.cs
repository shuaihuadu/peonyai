// Copyright (c) ShuaiHua Du. All rights reserved.

using System.Net;
using System.Text;
using PeonyAI.Abstractions.Agents;
using PeonyAI.Abstractions.Models;
using PeonyAI.Agents;
using PeonyAI.Models;
using PeonyAI.Storage;

namespace PeonyAI.Tests;

[TestClass]
public sealed class PeonyMafAndModelsTests
{
    private string _tempDir = string.Empty;
    private PeonySqliteStore _store = null!;

    [TestInitialize]
    public async Task InitializeAsync()
    {
        this._tempDir = Path.Combine(Path.GetTempPath(), $"peonyai-maf-{Guid.NewGuid():N}");
        Directory.CreateDirectory(this._tempDir);
        this._store = new PeonySqliteStore(Path.Combine(this._tempDir, "peonyai.db"));
        await this._store.InitializeAsync().ConfigureAwait(false);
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
        PeonyBuiltInAgentAdapter adapter = new(this._store, factory);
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
        PeonyBuiltInAgentAdapter adapter = new(this._store, factory);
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
        Assert.AreEqual("sk-ant-test-key", handler.CapturedApiKey);
        Assert.AreEqual("2023-06-01", handler.CapturedAnthropicVersion);
        Assert.AreEqual("Hello from Peony MAF!", combinedText);
        Assert.IsTrue(events.OfType<StepUpdatedEvent>().Any());
        Assert.IsTrue(events.OfType<RunCompletedEvent>().Any());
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
            this.CapturedApiKey = request.Headers.TryGetValues("x-api-key", out IEnumerable<string>? keys) ? keys.FirstOrDefault() : null;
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
