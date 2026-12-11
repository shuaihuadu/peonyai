// Copyright (c) ShuaiHua Du. All rights reserved.

using System.Net;
using System.Text;
using System.Text.Json;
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

    private sealed class FakeAzureHandler : HttpMessageHandler
    {
        public List<(string Path, string? Key, bool HasApiVersion, bool HasBearer, string? Model)> Requests { get; } = [];

        protected override async Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken cancellationToken)
        {
            string body = await request.Content!.ReadAsStringAsync(cancellationToken).ConfigureAwait(false);
            using JsonDocument document = JsonDocument.Parse(body);
            this.Requests.Add((request.RequestUri!.AbsolutePath,
                request.Headers.Authorization?.Parameter,
                request.RequestUri.Query.Contains("api-version=", StringComparison.Ordinal),
                request.Headers.Authorization is not null, document.RootElement.GetProperty("model").GetString()));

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
}
