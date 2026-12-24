// Copyright (c) ShuaiHua Du. All rights reserved.

using System.Net;
using System.Text;
using System.Text.Json;
using Azure.Core;
using Microsoft.Extensions.AI;
using PeonyAI.Models;

namespace PeonyAI.Tests;

[TestClass]
public sealed class PeonyMafAndModelsTests
{
    [TestMethod]
    public void ChatClientFactory_CreatesOpenAICompatibleClientWithoutApiKey()
    {
        // Arrange
        InMemoryModelSecretStore secrets = new();
        using FakeAzureHandler handler = new();
        ChatClientFactory factory = CreateFactory(secrets, new FakeHttpClientFactory(handler));
        ModelProviderConfig ollamaConfig = new(
            "ollama-local",
            "Local Ollama",
            ModelApiFormat.OpenAIChatCompletions,
            "http://127.0.0.1:11434/v1",
            "qwen3:latest",
            true,
            DateTimeOffset.UtcNow)
        { AuthenticationMethod = ModelAuthenticationMethod.None };

        // Act
        using Microsoft.Extensions.AI.IChatClient client = factory.CreateClient(ollamaConfig);

        // Assert
        Assert.IsNotNull(client);
    }

    [TestMethod]
    public async Task ChatClientFactory_KeepsCompatibleHarnessOnChatCompletionsAsync()
    {
        // Arrange
        ModelProviderConfig provider = new("compatible-harness", "Compatible", ModelApiFormat.OpenAIChatCompletions,
            "https://compatible.example/v1", "local-model", true, DateTimeOffset.UtcNow)
        { AuthenticationMethod = ModelAuthenticationMethod.None };
        using FakeAzureHandler handler = new();
        ChatClientFactory factory = CreateFactory(new InMemoryModelSecretStore(), new FakeHttpClientFactory(handler));

        // Act
        using IChatClient client = factory.CreateClient(provider);
        ChatResponse response = await client.GetResponseAsync("Hello").ConfigureAwait(false);

        // Assert
        Assert.AreEqual("OK", response.Text);
        Assert.AreEqual(1, handler.Requests.Count);
        Assert.AreEqual("/v1/chat/completions", handler.Requests[0].Path);
        Assert.AreEqual("local-model", handler.Requests[0].Model);
        Assert.IsNull(handler.Requests[0].Key);
        Assert.IsFalse(handler.Requests[0].HasBearer);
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
    public async Task AzureApiKey_UsesResponsesRouteAndRotatedCredentialAsync()
    {
        // Arrange
        ModelProviderConfig provider = new("azure-key", "Azure", ModelApiFormat.OpenAIResponses,
            "https://resource.openai.azure.com", "deployment-a", true, DateTimeOffset.UtcNow)
        { EndpointType = ModelEndpointType.Azure };
        InMemoryModelSecretStore secrets = new();
        secrets.SetSecret(provider.Id, "test-key-one");
        using FakeAzureHandler handler = new();
        ChatClientFactory factory = CreateFactory(secrets, new FakeHttpClientFactory(handler));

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
    public void AzureAuthentication_IsExplicitAndRejectsUnsupportedConfiguration()
    {
        // Arrange
        ModelProviderConfig provider = new("azure-auth", "Azure", ModelApiFormat.OpenAIResponses,
            "https://resource.openai.azure.com", "deployment", true, DateTimeOffset.UtcNow)
        { EndpointType = ModelEndpointType.Azure };
        InMemoryModelSecretStore secrets = new();
        using FakeAzureHandler handler = new();
        ChatClientFactory factory = CreateFactory(secrets, new FakeHttpClientFactory(handler));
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
            provider with { EndpointType = ModelEndpointType.Custom, AuthenticationMethod = ModelAuthenticationMethod.AzureCli },
        ];
        foreach (ModelProviderConfig config in invalid)
        {
            Assert.ThrowsExactly<ArgumentException>(() => ChatClientFactory.ValidateConfiguration(config));
        }
    }

    [TestMethod]
    [DataRow("openai.azure.com")]
    [DataRow("cognitiveservices.azure.com")]
    [DataRow("services.ai.azure.com")]
    public void DefaultAzureCredential_RequiresOfficialAzureResourceAndNoExplicitIdentity(string domain)
    {
        // Arrange
        ModelProviderConfig provider = new("azure-default", "Azure", ModelApiFormat.OpenAIResponses,
            $"https://resource.{domain}", "deployment", true, DateTimeOffset.UtcNow)
        {
            EndpointType = ModelEndpointType.Azure,
            AuthenticationMethod = ModelAuthenticationMethod.DefaultAzureCredential,
        };

        // Act
        ChatClientFactory.ValidateConfiguration(provider);

        // Assert
        ModelProviderConfig[] invalid =
        [
            provider with { EndpointType = ModelEndpointType.Custom },
            provider with { BaseUrl = $"https://{domain}" },
            provider with { BaseUrl = $"https://spoof{domain}" },
            provider with { BaseUrl = $"https://resource.{domain}.example.com" },
            provider with { BaseUrl = $"https://resource.{domain}:8443" },
            provider with { TenantId = "11111111-1111-1111-1111-111111111111" },
            provider with { ClientId = "22222222-2222-2222-2222-222222222222" },
            provider with { SubscriptionId = "33333333-3333-3333-3333-333333333333" },
        ];
        foreach (ModelProviderConfig config in invalid)
        {
            Assert.ThrowsExactly<ArgumentException>(() => ChatClientFactory.ValidateConfiguration(config));
        }
    }

    [TestMethod]
    [DataRow(ModelApiFormat.OpenAIChatCompletions, "/openai/v1/chat/completions")]
    [DataRow(ModelApiFormat.OpenAIResponses, "/openai/v1/responses")]
    [DataRow(ModelApiFormat.AnthropicMessages, "/anthropic/v1/messages")]
    public async Task DefaultAzureCredential_UsesBearerTokenInsteadOfSavedSecretAsync(ModelApiFormat format, string route)
    {
        // Arrange
        ModelProviderConfig provider = new("azure-default", "Azure", format,
            "https://resource.openai.azure.com", "deployment", true, DateTimeOffset.UtcNow)
        {
            EndpointType = ModelEndpointType.Azure,
            AuthenticationMethod = ModelAuthenticationMethod.DefaultAzureCredential,
        };
        InMemoryModelSecretStore secrets = new();
        secrets.SetSecret(provider.Id, "old-secret");
        using FakeAzureHandler handler = new();
        FixedAzureCredential credential = new();
        ChatClientFactory factory = CreateFactory(secrets, new FakeHttpClientFactory(handler),
            TokenModelAuthentication.CreateDefaultAzureStrategy(() => credential));

        // Act
        using IChatClient client = factory.CreateClient(provider);
        ChatResponse response = await client.GetResponseAsync("Hello").ConfigureAwait(false);

        // Assert
        Assert.AreEqual("OK", response.Text);
        Assert.AreEqual(route, handler.Requests.Single().Path);
        CollectionAssert.AreEqual(new[] { "Authorization:Bearer controlled-azure-token" }, handler.Credentials.Single());
        CollectionAssert.AreEqual(new[] { "https://cognitiveservices.azure.com/.default" }, credential.Scopes);
    }

    [TestMethod]
    [DataRow(ModelApiFormat.OpenAIChatCompletions, ModelEndpointType.OpenAI, "/v1/chat/completions", "Authorization")]
    [DataRow(ModelApiFormat.OpenAIResponses, ModelEndpointType.OpenAI, "/v1/responses", "Authorization")]
    [DataRow(ModelApiFormat.AnthropicMessages, ModelEndpointType.Anthropic, "/v1/messages", "x-api-key")]
    [DataRow(ModelApiFormat.GeminiGenerateContent, ModelEndpointType.Google, "/v1/models/test-model:generateContent", "x-goog-api-key")]
    [DataRow(ModelApiFormat.OpenAIChatCompletions, ModelEndpointType.Azure, "/openai/v1/chat/completions", "Authorization")]
    [DataRow(ModelApiFormat.AnthropicMessages, ModelEndpointType.Azure, "/anthropic/v1/messages", "x-api-key")]
    public async Task Protocols_SendExpectedRoutesAndSingleCredentialAsync(ModelApiFormat format, ModelEndpointType endpointType, string route, string header)
    {
        // Arrange
        ModelProviderConfig provider = new("protocol", "Protocol", format,
            endpointType == ModelEndpointType.Azure ? "https://resource.example" : null, "test-model", true, DateTimeOffset.UtcNow)
        {
            EndpointType = endpointType,
        };
        InMemoryModelSecretStore secrets = new();
        secrets.SetSecret(provider.Id, "test-secret");
        using FakeAzureHandler handler = new();
        ChatClientFactory factory = CreateFactory(secrets, new FakeHttpClientFactory(handler));

        // Act
        using IChatClient client = factory.CreateClient(provider);
        ChatResponse response = await client.GetResponseAsync("Hello").ConfigureAwait(false);

        // Assert
        Assert.AreEqual("OK", response.Text);
        Assert.HasCount(1, handler.Requests);
        Assert.AreEqual(route, handler.Requests[0].Path);
        Assert.AreEqual("test-secret", handler.Requests[0].Key);
        Assert.HasCount(1, handler.Credentials[0]);
        StringAssert.StartsWith(handler.Credentials[0][0], header + ":");
        Assert.AreEqual("test-model", handler.Requests[0].Model);
    }

    [TestMethod]
    [DataRow(ModelApiFormat.OpenAIChatCompletions)]
    [DataRow(ModelApiFormat.OpenAIResponses)]
    [DataRow(ModelApiFormat.AnthropicMessages)]
    public async Task AnonymousCustomEndpoints_SendNoCredentialAsync(ModelApiFormat format)
    {
        // Arrange
        ModelProviderConfig provider = new("anonymous", "Anonymous", format, "https://custom.example/v1", "test-model", true, DateTimeOffset.UtcNow)
        {
            AuthenticationMethod = ModelAuthenticationMethod.None,
        };
        InMemoryModelSecretStore secrets = new();
        secrets.SetSecret(provider.Id, "must-not-be-sent");
        using FakeAzureHandler handler = new();
        ChatClientFactory factory = CreateFactory(secrets, new FakeHttpClientFactory(handler));

        // Act
        using IChatClient client = factory.CreateClient(provider);
        ChatResponse response = await client.GetResponseAsync("Hello").ConfigureAwait(false);

        // Assert
        Assert.AreEqual("OK", response.Text);
        Assert.HasCount(1, handler.Requests);
        Assert.HasCount(0, handler.Credentials[0]);
    }

    [TestMethod]
    [DataRow(ModelApiFormat.OpenAIChatCompletions)]
    [DataRow(ModelApiFormat.AnthropicMessages)]
    public async Task AuthenticationStrategy_IsIndependentAndRunsForEveryRetryAsync(ModelApiFormat format)
    {
        // Arrange
        ModelProviderConfig provider = new("signed", "Signed", format, "https://signed.example/v1", "test-model", true, DateTimeOffset.UtcNow);
        using FakeAzureHandler handler = new() { FailuresRemaining = 1 };
        FakeHttpClientFactory httpFactory = new(handler);
        CountingAuthenticationStrategy strategy = new();
        ChatClientFactory factory = new(new ModelConnectionResolver(new InMemoryModelSecretStore(), [strategy]),
            [new OpenAIChatClientProvider(httpFactory), new ClaudeMessagesChatClientProvider(httpFactory)]);

        // Act
        using IChatClient client = factory.CreateClient(provider);
        ChatResponse response = await client.GetResponseAsync("Hello").ConfigureAwait(false);

        // Assert
        Assert.AreEqual("OK", response.Text);
        Assert.HasCount(2, handler.Requests);
        CollectionAssert.AreEqual(new[] { "signature-1", "signature-2" }, handler.Signatures.ToArray());
        Assert.IsTrue(handler.Credentials.All(static credentials => credentials.Count == 0));
    }

    [TestMethod]
    public void Registries_RejectDuplicatesAndUnsupportedProtocols()
    {
        // Arrange
        InMemoryModelSecretStore secrets = new();
        using FakeAzureHandler handler = new();
        FakeHttpClientFactory httpFactory = new(handler);
        NoneModelAuthenticationStrategy strategy = new();
        ModelConnectionResolver resolver = new(secrets, [strategy]);
        OpenAIChatClientProvider provider = new(httpFactory);
        ChatClientFactory factory = new(resolver, [provider]);
        ModelProviderConfig config = new("missing", "Missing", ModelApiFormat.OpenAIResponses, "https://custom.example/v1", "model", true, DateTimeOffset.UtcNow)
        {
            AuthenticationMethod = ModelAuthenticationMethod.None,
        };

        // Act
        Assert.ThrowsExactly<ArgumentException>(() => new ModelConnectionResolver(secrets, [strategy, strategy]));
        Assert.ThrowsExactly<ArgumentException>(() => new ChatClientFactory(resolver, [provider, provider]));

        // Assert
        Assert.ThrowsExactly<NotSupportedException>(() => factory.CreateClient(config));
        Assert.HasCount(0, handler.Requests);
    }

    [TestMethod]
    [DataRow(ModelApiFormat.OpenAIChatCompletions)]
    [DataRow(ModelApiFormat.OpenAIResponses)]
    [DataRow(ModelApiFormat.AnthropicMessages)]
    [DataRow(ModelApiFormat.GeminiGenerateContent)]
    public async Task Protocols_ParseStreamingTextAsync(ModelApiFormat format)
    {
        // Arrange
        ModelProviderConfig config = new("stream", "Stream", format, "https://custom.example/v1", "test-model", true, DateTimeOffset.UtcNow);
        InMemoryModelSecretStore secrets = new();
        secrets.SetSecret(config.Id, "test-secret");
        using FakeAzureHandler handler = new();
        using IChatClient client = CreateFactory(secrets, new FakeHttpClientFactory(handler)).CreateClient(config);
        StringBuilder text = new();

        // Act
        await foreach (ChatResponseUpdate update in client.GetStreamingResponseAsync("Hello"))
        {
            text.Append(update.Text);
        }

        // Assert
        Assert.AreEqual("OK", text.ToString());
        Assert.HasCount(1, handler.Requests);
        Assert.HasCount(1, handler.Credentials[0]);
    }

    [TestMethod]
    [DataRow(ModelApiFormat.OpenAIChatCompletions)]
    [DataRow(ModelApiFormat.OpenAIResponses)]
    [DataRow(ModelApiFormat.AnthropicMessages)]
    [DataRow(ModelApiFormat.GeminiGenerateContent)]
    public async Task Protocols_ParseToolCallsAndSendResultsAsync(ModelApiFormat format)
    {
        // Arrange
        ModelProviderConfig config = new("tools", "Tools", format, "https://custom.example/v1", "test-model", true, DateTimeOffset.UtcNow);
        InMemoryModelSecretStore secrets = new();
        secrets.SetSecret(config.Id, "test-secret");
        using FakeAzureHandler handler = new() { ReturnToolCall = true };
        using IChatClient client = CreateFactory(secrets, new FakeHttpClientFactory(handler)).CreateClient(config);
        List<ChatMessage> messages = [new(ChatRole.User, "Read report.md")];
        ChatOptions options = new() { Tools = [AIFunctionFactory.Create((string path) => path, "read_file")] };

        // Act
        ChatResponse first = await client.GetResponseAsync(messages, options).ConfigureAwait(false);
        FunctionCallContent call = first.Messages.SelectMany(message => message.Contents).OfType<FunctionCallContent>().Single();
        messages.AddRange(first.Messages);
        messages.Add(new(ChatRole.Tool, [new FunctionResultContent(call.CallId, "file-content")]));
        ChatResponse second = await client.GetResponseAsync(messages, options).ConfigureAwait(false);

        // Assert
        Assert.AreEqual("read_file", call.Name);
        Assert.AreEqual("report.md", call.Arguments!["path"]?.ToString());
        Assert.AreEqual("OK", second.Text);
        Assert.HasCount(2, handler.Bodies);
        StringAssert.Contains(handler.Bodies[0], "read_file");
        StringAssert.Contains(handler.Bodies[1], "file-content");
        StringAssert.Contains(handler.Bodies[1], "read_file");
        Assert.IsTrue(handler.Credentials.All(credentials => credentials.Count == 1));
    }

    [TestMethod]
    [DataRow(0, 0, 0)]
    [DataRow(10, 4, 14)]
    [DataRow(10, -1, -1)]
    public async Task RunUsage_AggregatesCompleteCallsWithoutCountingRepeatedReadingsAsync(int first, int second, int expected)
    {
        // Arrange
        ModelProviderConfig config = new("usage", "Usage", ModelApiFormat.OpenAIChatCompletions, "https://custom.example/v1", "requested-model", true, DateTimeOffset.UtcNow);
        InMemoryModelSecretStore secrets = new();
        secrets.SetSecret(config.Id, "test-secret");
        using FakeAzureHandler handler = new();
        handler.StreamTokenTotals.Enqueue(first);
        handler.StreamTokenTotals.Enqueue(second);
        using RunUsageChatClient client = new(CreateFactory(secrets, new FakeHttpClientFactory(handler)).CreateClient(config), "requested-model");

        // Act
        foreach (string prompt in new[] { "First", "Second" })
        {
            await foreach (ChatResponseUpdate update in client.GetStreamingResponseAsync(prompt))
            {
                Assert.IsTrue(update.Text is "" or "OK");
            }
        }

        RunCompletedEvent completed = client.Complete();

        // Assert
        Assert.AreEqual("test-model", completed.ModelId);
        Assert.AreEqual(expected < 0 ? (long?)null : expected, completed.TotalTokenCount);
    }

    [TestMethod]
    public async Task RunTodoTool_PublishesFullValidatedSnapshotAndAllowsEmptyListAsync()
    {
        // Arrange
        List<AgentRunEvent> events = [];
        AIFunction tool = new PeonyRunTodoTool(events.Add).Create();
        AIFunctionArguments Arguments(string status) => new()
        {
            ["items"] = JsonSerializer.SerializeToElement(new[] { new { content = "Read files", status } }),
        };

        // Act
        await tool.InvokeAsync(Arguments("in_progress")).ConfigureAwait(false);
        await tool.InvokeAsync(Arguments("unknown")).ConfigureAwait(false);
        await tool.InvokeAsync(new() { ["items"] = JsonSerializer.SerializeToElement(Array.Empty<RunTodoItem>()) }).ConfigureAwait(false);

        // Assert
        Assert.HasCount(2, events);
        RunTodoUpdatedEvent plan = Assert.IsInstanceOfType<RunTodoUpdatedEvent>(events[0]);
        Assert.AreEqual(new RunTodoItem("Read files", "in_progress"), plan.Items.Single());
        Assert.IsEmpty(Assert.IsInstanceOfType<RunTodoUpdatedEvent>(events[1]).Items);
    }

    private static ChatClientFactory CreateFactory(IModelSecretStore secrets, IHttpClientFactory httpFactory,
        IModelAuthenticationStrategy? defaultAzureStrategy = null) => new(
        new ModelConnectionResolver(secrets, [new NoneModelAuthenticationStrategy(), new ApiKeyModelAuthenticationStrategy(),
            new AzureCliModelAuthenticationStrategy(), new ClientSecretModelAuthenticationStrategy(),
            .. defaultAzureStrategy is null ? [] : new[] { defaultAzureStrategy }]),
        [new OpenAIChatClientProvider(httpFactory), new OpenAIResponsesChatClientProvider(httpFactory),
            new ClaudeMessagesChatClientProvider(httpFactory), new GeminiGenerateContentChatClientProvider(httpFactory)]);

    private sealed class FixedAzureCredential : TokenCredential
    {
        public string[] Scopes { get; private set; } = [];

        public override AccessToken GetToken(TokenRequestContext requestContext, CancellationToken cancellationToken)
        {
            this.Scopes = requestContext.Scopes;
            return new AccessToken("controlled-azure-token", DateTimeOffset.UtcNow.AddMinutes(5));
        }

        public override ValueTask<AccessToken> GetTokenAsync(TokenRequestContext requestContext, CancellationToken cancellationToken) =>
            ValueTask.FromResult(this.GetToken(requestContext, cancellationToken));
    }

    private sealed class FakeAzureHandler : HttpMessageHandler
    {
        public List<(string Path, string? Key, bool HasApiVersion, bool HasBearer, string? Model)> Requests { get; } = [];

        public List<List<string>> Credentials { get; } = [];

        public List<string?> Signatures { get; } = [];

        public int FailuresRemaining { get; set; }

        public bool ReturnToolCall { get; set; }

        public List<string> Bodies { get; } = [];

        public Queue<int> StreamTokenTotals { get; } = new();

        protected override async Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken cancellationToken)
        {
            string body = await request.Content!.ReadAsStringAsync(cancellationToken).ConfigureAwait(false);
            this.Bodies.Add(body);
            using JsonDocument document = JsonDocument.Parse(body);
            string? model = document.RootElement.TryGetProperty("model", out JsonElement modelElement) ? modelElement.GetString() :
                request.RequestUri!.AbsolutePath.Split("/models/", StringSplitOptions.None)[1].Split(':')[0];
            List<string> credentials = request.Headers.Where(static header => header.Key.Equals("Authorization", StringComparison.OrdinalIgnoreCase)
                || header.Key.Equals("api-key", StringComparison.OrdinalIgnoreCase) || header.Key.Equals("x-api-key", StringComparison.OrdinalIgnoreCase)
                || header.Key.Equals("x-goog-api-key", StringComparison.OrdinalIgnoreCase)).SelectMany(static header => header.Value.Select(value => header.Key + ":" + value)).ToList();
            this.Credentials.Add(credentials);
            this.Signatures.Add(request.Headers.TryGetValues("X-Test-Signature", out IEnumerable<string>? signatures) ? signatures.Single() : null);
            this.Requests.Add((request.RequestUri!.AbsolutePath,
                request.Headers.Authorization?.Parameter ?? credentials.SingleOrDefault()?.Split(':', 2)[1],
                request.RequestUri.Query.Contains("api-version=", StringComparison.Ordinal),
                request.Headers.Authorization is not null, model));

            if (this.FailuresRemaining > 0)
            {
                this.FailuresRemaining--;
                HttpResponseMessage retry = new(HttpStatusCode.TooManyRequests) { Content = new StringContent("{}", Encoding.UTF8, "application/json") };
                retry.Headers.TryAddWithoutValidation("Retry-After", "0");
                return retry;
            }

            bool streaming = document.RootElement.TryGetProperty("stream", out JsonElement stream) && stream.GetBoolean()
                || request.RequestUri.AbsolutePath.EndsWith(":streamGenerateContent", StringComparison.Ordinal);
            if (streaming)
            {
                string events = request.RequestUri.AbsolutePath switch
                {
                    string path when path.EndsWith("/chat/completions", StringComparison.Ordinal) => "data: {\"id\":\"chat-test\",\"object\":\"chat.completion.chunk\",\"created\":1700000000,\"model\":\"test-model\",\"choices\":[{\"index\":0,\"delta\":{\"role\":\"assistant\",\"content\":\"OK\"},\"finish_reason\":null}]}\n\ndata: [DONE]\n\n",
                    string path when path.EndsWith("/responses", StringComparison.Ordinal) => "event: response.output_text.delta\ndata: {\"type\":\"response.output_text.delta\",\"sequence_number\":1,\"item_id\":\"msg-test\",\"output_index\":0,\"content_index\":0,\"delta\":\"OK\"}\n\n",
                    string path when path.EndsWith("/messages", StringComparison.Ordinal) => "event: message_start\ndata: {\"type\":\"message_start\",\"message\":{\"id\":\"msg-test\",\"type\":\"message\",\"role\":\"assistant\",\"model\":\"test-model\",\"content\":[],\"stop_reason\":null,\"stop_sequence\":null,\"usage\":{\"input_tokens\":1,\"output_tokens\":0}}}\n\nevent: content_block_start\ndata: {\"type\":\"content_block_start\",\"index\":0,\"content_block\":{\"type\":\"text\",\"text\":\"\"}}\n\nevent: content_block_delta\ndata: {\"type\":\"content_block_delta\",\"index\":0,\"delta\":{\"type\":\"text_delta\",\"text\":\"OK\"}}\n\nevent: content_block_stop\ndata: {\"type\":\"content_block_stop\",\"index\":0}\n\nevent: message_stop\ndata: {\"type\":\"message_stop\"}\n\n",
                    _ => "data: {\"candidates\":[{\"content\":{\"role\":\"model\",\"parts\":[{\"text\":\"OK\"}]},\"finishReason\":\"STOP\"}],\"modelVersion\":\"test-model\"}\n\n",
                };
                if (this.StreamTokenTotals.TryDequeue(out int total) && total >= 0)
                {
                    string usage = "data: " + JsonSerializer.Serialize(new
                    {
                        id = "chat-test",
                        @object = "chat.completion.chunk",
                        created = 1700000000,
                        model = "test-model",
                        choices = Array.Empty<object>(),
                        usage = new { prompt_tokens = total, completion_tokens = 0, total_tokens = total },
                    }) + "\n\n";
                    events = events.Replace("data: [DONE]", usage + usage + "data: [DONE]", StringComparison.Ordinal);
                }

                return new HttpResponseMessage(HttpStatusCode.OK) { Content = new StringContent(events, Encoding.UTF8, "text/event-stream") };
            }

            if (this.ReturnToolCall && this.Requests.Count == 1)
            {
                string toolResponse = request.RequestUri.AbsolutePath switch
                {
                    string path when path.EndsWith("/chat/completions", StringComparison.Ordinal) => """
                        {"id":"chat-test","object":"chat.completion","created":1700000000,"model":"test-model","choices":[{"index":0,"message":{"role":"assistant","tool_calls":[{"id":"call-test","type":"function","function":{"name":"read_file","arguments":"{\"path\":\"report.md\"}"}}]},"finish_reason":"tool_calls"}]}
                        """,
                    string path when path.EndsWith("/responses", StringComparison.Ordinal) => """
                        {"id":"resp-test","object":"response","created_at":1700000000,"model":"test-model","status":"completed","output":[{"type":"function_call","id":"fc-test","call_id":"call-test","name":"read_file","arguments":"{\"path\":\"report.md\"}","status":"completed"}],"usage":{"input_tokens":1,"output_tokens":1,"total_tokens":2}}
                        """,
                    string path when path.EndsWith("/messages", StringComparison.Ordinal) => """
                        {"id":"msg-test","type":"message","role":"assistant","model":"test-model","content":[{"type":"tool_use","id":"call-test","name":"read_file","input":{"path":"report.md"}}],"stop_reason":"tool_use","stop_sequence":null,"usage":{"input_tokens":1,"output_tokens":1}}
                        """,
                    _ => """
                        {"candidates":[{"content":{"role":"model","parts":[{"functionCall":{"id":"call-test","name":"read_file","args":{"path":"report.md"}}}]},"finishReason":"STOP"}],"modelVersion":"test-model"}
                        """,
                };
                return new HttpResponseMessage(HttpStatusCode.OK) { Content = new StringContent(toolResponse, Encoding.UTF8, "application/json") };
            }

            if (request.RequestUri.AbsolutePath.EndsWith("/messages", StringComparison.Ordinal))
            {
                return new HttpResponseMessage(HttpStatusCode.OK)
                {
                    Content = new StringContent("""
                        {"id":"msg-test","type":"message","role":"assistant","model":"test-model","content":[{"type":"text","text":"OK"}],"stop_reason":"end_turn","stop_sequence":null,"usage":{"input_tokens":1,"output_tokens":1}}
                        """, Encoding.UTF8, "application/json"),
                };
            }

            if (request.RequestUri.AbsolutePath.EndsWith(":generateContent", StringComparison.Ordinal))
            {
                return new HttpResponseMessage(HttpStatusCode.OK)
                {
                    Content = new StringContent("""
                        {"candidates":[{"content":{"role":"model","parts":[{"text":"OK"}]},"finishReason":"STOP"}],"usageMetadata":{"promptTokenCount":1,"candidatesTokenCount":1,"totalTokenCount":2},"modelVersion":"test-model"}
                        """, Encoding.UTF8, "application/json"),
                };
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

    private sealed class CountingAuthenticationStrategy : IModelAuthenticationStrategy
    {
        public ModelAuthenticationMethod AuthenticationMethod => ModelAuthenticationMethod.ApiKey;

        public ModelAuthentication Resolve(ModelProviderConfig config, string? secret) => new CountingAuthentication();

        private sealed class CountingAuthentication : ModelAuthentication
        {
            private int _requests;

            public override ValueTask AuthenticateAsync(HttpRequestMessage request, CancellationToken cancellationToken)
            {
                request.Headers.Add("X-Test-Signature", "signature-" + Interlocked.Increment(ref this._requests));
                return ValueTask.CompletedTask;
            }
        }
    }

    private sealed class FakeHttpClientFactory(HttpMessageHandler handler) : IHttpClientFactory
    {
        public HttpClient CreateClient(string name) => new(handler, disposeHandler: false);
    }
}
