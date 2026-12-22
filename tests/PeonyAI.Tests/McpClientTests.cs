// Copyright (c) ShuaiHua Du. All rights reserved.

using System.Collections.Concurrent;
using System.Diagnostics;
using System.Globalization;
using System.Net;
using System.Text;
using System.Text.Json;
using System.Threading.Channels;
using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Http;
using Microsoft.Extensions.AI;
using Microsoft.Extensions.Logging;

namespace PeonyAI.Tests;

[TestClass]
public sealed class McpClientTests
{
    [TestMethod]
    public async Task Probe_DiscoversToolsAndReportsProtocolErrorsAsync()
    {
        // Arrange
        using WireServer server = new();
        RecordingLogger<McpClientManager> logger = new();
        McpClientManager manager = new(new ClientFactory(server), logger);
        McpServerDefinition definition = CreateDefinition() with { Id = "protocol-probe-test" };

        // Act
        McpTestResult available = await manager.TestServerAsync(definition).ConfigureAwait(false);
        server.FailList = true;
        McpTestResult failed = await manager.TestServerAsync(definition).ConfigureAwait(false);

        // Assert
        Assert.IsTrue(available.Success, available.Message);
        Assert.IsNull(available.ErrorCode);
        CollectionAssert.AreEqual(new[] { "echo" }, available.ToolNames.ToArray());
        Assert.IsFalse(failed.Success);
        Assert.AreEqual("mcp.connection_failed", failed.ErrorCode);
        Assert.HasCount(0, failed.ToolNames);
        StringAssert.Contains(failed.Message, "Check the service settings");
        Assert.DoesNotContain("Protocol test failure", failed.Message);
        Assert.DoesNotContain(definition.Endpoint, failed.Message);
        (LogLevel level, string message, Exception? exception) = logger.Entries.Single();
        Assert.AreEqual(LogLevel.Warning, level);
        StringAssert.Contains(message, definition.Id);
        Assert.DoesNotContain("Protocol test failure", message);
        Assert.DoesNotContain(definition.Endpoint, message);
        Assert.IsNull(exception);
    }

    [TestMethod]
    public async Task Probe_PropagatesCallerCancellationWithoutLoggingFailureAsync()
    {
        // Arrange
        using WireServer server = new();
        RecordingLogger<McpClientManager> logger = new();
        McpClientManager manager = new(new ClientFactory(server), logger);
        McpServerDefinition definition = CreateDefinition();
        using CancellationTokenSource cancellation = new();
        await cancellation.CancelAsync().ConfigureAwait(false);

        // Act
        Task ProbeAsync() => manager.TestServerAsync(definition, cancellation.Token);

        // Assert
        await Assert.ThrowsAsync<OperationCanceledException>(ProbeAsync).ConfigureAwait(false);
        Assert.HasCount(0, logger.Entries);
    }

    [TestMethod]
    public async Task Probe_ConnectsToLocalHttpAndReleasesLegacySseStreamAsync()
    {
        using WireServer server = new();
        Channel<string> replies = Channel.CreateUnbounded<string>();
        TaskCompletionSource disconnected = new(TaskCreationOptions.RunContinuationsAsynchronously);
        WebApplicationBuilder builder = WebApplication.CreateSlimBuilder();
        builder.WebHost.UseUrls("http://127.0.0.1:0");
        await using WebApplication app = builder.Build();
        app.MapPost("/stream", async (HttpContext context) =>
        {
            using JsonDocument frame = await JsonDocument.ParseAsync(context.Request.Body, cancellationToken: context.RequestAborted).ConfigureAwait(false);
            object? response = server.Handle(frame.RootElement);
            return response is null ? Results.Accepted() : Results.Json(response);
        });
        app.MapGet("/legacy", async (HttpContext context) =>
        {
            context.Response.ContentType = "text/event-stream";
            try
            {
                await context.Response.WriteAsync("event: endpoint\ndata: /legacy/messages\n\n", context.RequestAborted).ConfigureAwait(false);
                await foreach (string reply in replies.Reader.ReadAllAsync(context.RequestAborted).ConfigureAwait(false))
                {
                    await context.Response.WriteAsync($"event: message\ndata: {reply}\n\n", context.RequestAborted).ConfigureAwait(false);
                }
            }
            finally
            {
                disconnected.TrySetResult();
            }
        });
        app.MapPost("/legacy/messages", async (HttpContext context) =>
        {
            using JsonDocument frame = await JsonDocument.ParseAsync(context.Request.Body, cancellationToken: context.RequestAborted).ConfigureAwait(false);
            if (server.Handle(frame.RootElement) is { } response)
            {
                await replies.Writer.WriteAsync(JsonSerializer.Serialize(response), context.RequestAborted).ConfigureAwait(false);
            }

            return Results.Accepted();
        });
        await app.StartAsync().ConfigureAwait(false);
        using SocketsHttpHandler handler = new();
        McpClientManager manager = new(new ClientFactory(handler));
        string address = app.Urls.Single();

        foreach (string path in new[] { "/stream", "/legacy" })
        {
            McpTestResult result = await manager.TestServerAsync(CreateDefinition() with { Endpoint = address + path }).ConfigureAwait(false);
            Assert.IsTrue(result.Success, result.Message);
            CollectionAssert.AreEqual(new[] { "echo" }, result.ToolNames.ToArray());
        }

        await disconnected.Task.WaitAsync(TimeSpan.FromSeconds(5)).ConfigureAwait(false);
    }

    [TestMethod]
    public async Task Probe_DiscoversLocalStdioToolsAndReapsProcessAsync()
    {
        DirectoryInfo directory = Directory.CreateTempSubdirectory("peonyai-mcp-");
        string source = Path.Combine(directory.FullName, "Server.cs");
        try
        {
            await File.WriteAllTextAsync(source, """
                #:property PublishAot=false
                using System.Text.Json;

                while (Console.ReadLine() is { } line)
                {
                    using var document = JsonDocument.Parse(line);
                    var frame = document.RootElement;
                    if (!frame.TryGetProperty("id", out var id)) continue;
                    object? result = frame.GetProperty("method").GetString() switch
                    {
                        "initialize" => new { protocolVersion = frame.GetProperty("params").GetProperty("protocolVersion"),
                            serverInfo = new { name = "stdio-test", version = "1" },
                            capabilities = new { tools = new Dictionary<string, object>() } },
                        "tools/list" => new { tools = new[] { new { name = $"pid_{Environment.ProcessId}", inputSchema = new { type = "object" } } } },
                        _ => null,
                    };
                    object response = result is null
                        ? new { jsonrpc = "2.0", id, error = new { code = -32601, message = "Method not found" } }
                        : new { jsonrpc = "2.0", id, result };
                    Console.WriteLine(JsonSerializer.Serialize(response));
                }
                """).ConfigureAwait(false);
            using WireServer server = new();
            McpClientManager manager = new(new ClientFactory(server));
            McpTestResult result = await manager.TestServerAsync(CreateDefinition() with
            {
                TransportType = McpTransportType.Stdio,
                Endpoint = $"dotnet run --no-launch-profile --file \"{source}\"",
            }).ConfigureAwait(false);

            Assert.IsTrue(result.Success, result.Message);
            string tool = result.ToolNames.Single();
            Assert.StartsWith("pid_", tool);
            int processId = int.Parse(tool.AsSpan(4), CultureInfo.InvariantCulture);
            using Process? process = FindProcess(processId);
            if (process is not null)
            {
                using CancellationTokenSource timeout = new(TimeSpan.FromSeconds(5));
                await process.WaitForExitAsync(timeout.Token).ConfigureAwait(false);
            }
        }
        finally
        {
            directory.Delete(recursive: true);
        }
    }

    [TestMethod]
    public async Task Tools_AreInteractiveOnlyAndRequireApprovalBeforeCallingAsync()
    {
        // Arrange
        using WireServer server = new();
        InMemoryApprovalBroker broker = new();
        PeonyMcpTools registry = new(new Repository(CreateDefinition()), new(new ClientFactory(server)), broker);
        await using PeonyMcpToolSession session = new();
        AgentRunRequest request = new(Guid.NewGuid(), Path.GetTempPath(), "Echo a value", AgentExecutionMode.AutoHandle);
        List<AITool> tools = [];
        List<AgentRunEvent> events = [];
        using CancellationTokenSource cancellation = new();

        // Act
        await registry.AddToolsAsync(request, tools, session, events.Add, CancellationToken.None).ConfigureAwait(false);
        await registry.AddToolsAsync(request with { CanApproveMcpCalls = true, ExecutionMode = AgentExecutionMode.PlanOnly }, tools, session, events.Add, CancellationToken.None).ConfigureAwait(false);
        Assert.HasCount(0, tools);
        await registry.AddToolsAsync(request with { CanApproveMcpCalls = true }, tools, session, events.Add, CancellationToken.None).ConfigureAwait(false);
        AIFunction tool = (AIFunction)tools.Single();
        Task<object?> rejected = tool.InvokeAsync().AsTask();
        Assert.AreEqual(0, server.CallCount);
        Assert.IsTrue(broker.SubmitDecision(events.OfType<ApprovalRequiredEvent>().Last().ApprovalId, new(ApprovalAction.Deny)));
        await rejected.ConfigureAwait(false);
        Task<object?> cancelled = tool.InvokeAsync(cancellationToken: cancellation.Token).AsTask();
        await cancellation.CancelAsync().ConfigureAwait(false);
        await Assert.ThrowsAsync<OperationCanceledException>(() => cancelled).ConfigureAwait(false);
        Assert.AreEqual(0, server.CallCount);
        Task<object?> allowed = tool.InvokeAsync().AsTask();
        Assert.IsTrue(broker.SubmitDecision(events.OfType<ApprovalRequiredEvent>().Last().ApprovalId, new(ApprovalAction.AllowOnce)));
        object? result = await allowed.ConfigureAwait(false);

        // Assert
        Assert.AreEqual(1, server.CallCount);
        Assert.Contains("echoed", JsonSerializer.Serialize(result));
        Assert.HasCount(3, events.OfType<ApprovalRequiredEvent>().ToArray());
        Assert.IsTrue(events.OfType<ApprovalRequiredEvent>().All(approval => approval.SingleUse));
    }

    private static McpServerDefinition CreateDefinition() => new("test", "Wire test", McpTransportType.Http, "http://localhost/mcp", true, DateTimeOffset.UtcNow);

    internal sealed class RecordingLogger<TCategory> : ILogger<TCategory>
    {
        private readonly ConcurrentQueue<(LogLevel Level, string Message, Exception? Exception)> _entries = new();
        private readonly TaskCompletionSource _firstEntry = new(TaskCreationOptions.RunContinuationsAsynchronously);

        public (LogLevel Level, string Message, Exception? Exception)[] Entries => this._entries.ToArray();

        public Task FirstEntry => this._firstEntry.Task;

        public IDisposable? BeginScope<TState>(TState state) where TState : notnull => null;

        public bool IsEnabled(LogLevel logLevel) => logLevel != LogLevel.None;

        public void Log<TState>(LogLevel logLevel, EventId eventId, TState state, Exception? exception, Func<TState, Exception?, string> formatter)
        {
            this._entries.Enqueue((logLevel, formatter(state, exception), exception));
            this._firstEntry.TrySetResult();
        }
    }

    private static Process? FindProcess(int id)
    {
        try
        {
            return Process.GetProcessById(id);
        }
        catch (ArgumentException)
        {
            return null;
        }
    }

    private sealed class Repository(McpServerDefinition server) : IMcpServerRepository
    {
        public Task<IReadOnlyList<McpServerDefinition>> ListMcpServersAsync(CancellationToken cancellationToken = default) =>
            Task.FromResult<IReadOnlyList<McpServerDefinition>>([server]);

        public Task<McpServerDefinition> UpsertMcpServerAsync(McpServerDefinition definition, CancellationToken cancellationToken = default) =>
            throw new NotSupportedException();

        public Task<bool> DeleteMcpServerAsync(string id, CancellationToken cancellationToken = default) =>
            throw new NotSupportedException();
    }

    private sealed class ClientFactory(HttpMessageHandler handler) : IHttpClientFactory
    {
        public HttpClient CreateClient(string name) => new(handler, disposeHandler: false);
    }

    private sealed class WireServer : HttpMessageHandler
    {
        private int _callCount;

        public bool FailList { get; set; }

        public int CallCount => Volatile.Read(ref this._callCount);

        protected override async Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken cancellationToken)
        {
            if (request.Method == HttpMethod.Delete)
            {
                return new(HttpStatusCode.OK);
            }

            if (request.Content is null)
            {
                return new(HttpStatusCode.MethodNotAllowed);
            }

            using JsonDocument document = JsonDocument.Parse(await request.Content.ReadAsStringAsync(cancellationToken).ConfigureAwait(false));
            object? response = this.Handle(document.RootElement);
            return response is null ? new(HttpStatusCode.Accepted) : new(HttpStatusCode.OK)
            {
                Content = new StringContent(JsonSerializer.Serialize(response), Encoding.UTF8, "application/json"),
            };
        }

        public object? Handle(JsonElement frame)
        {
            if (!frame.TryGetProperty("id", out JsonElement id))
            {
                return null;
            }

            object? result = frame.GetProperty("method").GetString() switch
            {
                "initialize" => new
                {
                    protocolVersion = frame.GetProperty("params").GetProperty("protocolVersion").GetString(),
                    serverInfo = new { name = "wire-test", version = "1" },
                    capabilities = new { tools = new Dictionary<string, object>() },
                },
                "tools/list" when !this.FailList => new { tools = new[] { new { name = "echo", description = "Echo a value", inputSchema = new { type = "object" } } } },
                "tools/call" => this.Call(),
                _ => null,
            };
            return result is null
                ? new { jsonrpc = "2.0", id = id.Clone(), error = new { code = -32603, message = "Protocol test failure" } }
                : new { jsonrpc = "2.0", id = id.Clone(), result };
        }

        private object Call()
        {
            Interlocked.Increment(ref this._callCount);
            return new { content = new[] { new { type = "text", text = "echoed" } } };
        }
    }
}
