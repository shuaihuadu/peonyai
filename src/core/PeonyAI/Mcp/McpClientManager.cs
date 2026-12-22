// Copyright (c) ShuaiHua Du. All rights reserved.

using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Logging.Abstractions;
using ModelContextProtocol.Client;

namespace PeonyAI;

/// <summary>
/// 负责测试本机 Stdio 或远程 HTTP MCP 服务的连通性并探测其公开的工具列表。
/// </summary>
/// <param name="httpClientFactory">HTTP 客户端工厂。</param>
/// <param name="logger">记录 MCP 连接测试的故障。</param>
public sealed class McpClientManager(IHttpClientFactory httpClientFactory, ILogger<McpClientManager> logger)
{
    /// <summary>
    /// 创建不输出运行日志的 MCP 客户端管理器。
    /// </summary>
    /// <param name="httpClientFactory">HTTP 客户端工厂。</param>
    public McpClientManager(IHttpClientFactory httpClientFactory)
        : this(httpClientFactory, NullLogger<McpClientManager>.Instance)
    {
    }

    /// <summary>
    /// 测试指定 MCP 服务能否连接，并读取它公开的工具列表。
    /// </summary>
    /// <param name="server">MCP 服务定义。</param>
    /// <param name="cancellationToken">取消令牌。</param>
    /// <returns>连通性测试与探测到的工具列表。</returns>
    /// <remarks>连接或读取工具列表失败时返回可公开的提示，不透传服务端错误正文。测试限时 15 秒；调用方取消时不返回测试结果。</remarks>
    public async Task<McpTestResult> TestServerAsync(
        McpServerDefinition server,
        CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(server);
        using CancellationTokenSource timeoutCts = CancellationTokenSource.CreateLinkedTokenSource(cancellationToken);
        timeoutCts.CancelAfter(TimeSpan.FromSeconds(15));

        try
        {
            await using McpClient client = await this.ConnectAsync(server, timeoutCts.Token).ConfigureAwait(false);
            IList<McpClientTool> tools = await client.ListToolsAsync(cancellationToken: timeoutCts.Token).ConfigureAwait(false);
            return new(true, $"Connected ({tools.Count} tools)", tools.Select(tool => tool.Name).ToArray());
        }
        catch (Exception exception) when (!cancellationToken.IsCancellationRequested)
        {
            bool timedOut = timeoutCts.IsCancellationRequested;
            logger.LogWarning("MCP connection test failed for server {ServerId}: {ErrorType}; timed out: {TimedOut}.",
                server.Id, exception.GetType().Name, timedOut);
            string message = timedOut
                ? "The MCP connection test timed out. Check that the service is running and reachable."
                : "Could not connect to the MCP service or list its tools. Check the service settings and try again.";
            return new(false, message, [])
            {
                ErrorCode = timedOut ? "mcp.connection_timeout" : "mcp.connection_failed",
            };
        }
    }

    internal async Task<McpClient> ConnectAsync(McpServerDefinition server, CancellationToken cancellationToken)
    {
        IClientTransport transport;
        if (server.TransportType == McpTransportType.Http)
        {
            if (!Uri.TryCreate(server.Endpoint, UriKind.Absolute, out Uri? endpoint) || endpoint.Scheme is not ("http" or "https"))
            {
                throw new ArgumentException("MCP endpoint must be an HTTP or HTTPS URL.", nameof(server));
            }

#pragma warning disable CA2000
            transport = new HttpClientTransport(new HttpClientTransportOptions { Endpoint = endpoint, Name = server.Name }, httpClientFactory.CreateClient("mcp-http"), ownsHttpClient: true);
#pragma warning restore CA2000
        }
        else
        {
            IReadOnlyList<string> parts = SplitCommandLine(server.Endpoint);
            if (parts.Count == 0)
            {
                throw new ArgumentException("MCP command line is empty.", nameof(server));
            }

            transport = new StdioClientTransport(new StdioClientTransportOptions
            {
                Name = server.Name,
                Command = parts[0],
                Arguments = parts.Skip(1).ToArray(),
                WorkingDirectory = Environment.CurrentDirectory,
                ShutdownTimeout = TimeSpan.FromSeconds(2),
            });
        }

        try
        {
            return await McpClient.CreateAsync(transport, cancellationToken: cancellationToken).ConfigureAwait(false);
        }
        catch
        {
            if (transport is IAsyncDisposable disposable)
            {
                await disposable.DisposeAsync().ConfigureAwait(false);
            }

            throw;
        }
    }

    /// <summary>
    /// 按空白和引号拆分本地 Stdio 启动命令行。
    /// </summary>
    /// <param name="commandLine">完整命令行文本。</param>
    /// <returns>拆分后的命令与参数列表。</returns>
    public static IReadOnlyList<string> SplitCommandLine(string commandLine)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(commandLine);
        List<string> tokens = [];
        StringBuilder current = new();
        bool inQuotes = false;
        char quoteChar = '\0';

        foreach (char ch in commandLine.Trim())
        {
            if (inQuotes)
            {
                if (ch == quoteChar)
                {
                    inQuotes = false;
                }
                else
                {
                    current.Append(ch);
                }

                continue;
            }

            if (ch is '"' or '\'')
            {
                inQuotes = true;
                quoteChar = ch;
            }
            else if (char.IsWhiteSpace(ch))
            {
                if (current.Length > 0)
                {
                    tokens.Add(current.ToString());
                    current.Clear();
                }
            }
            else
            {
                current.Append(ch);
            }
        }

        if (current.Length > 0)
        {
            tokens.Add(current.ToString());
        }

        return tokens;
    }

    /// <summary>
    /// 从 MCP `tools/list` JSON-RPC 响应中提取工具名称列表。
    /// </summary>
    /// <param name="json">JSON 响应文本。</param>
    /// <returns>工具名称列表。</returns>
    public static IReadOnlyList<string> ExtractToolNames(string json)
    {
        if (string.IsNullOrWhiteSpace(json))
        {
            return [];
        }

        List<string> names = [];
        try
        {
            using JsonDocument doc = JsonDocument.Parse(json);
            if (doc.RootElement.TryGetProperty("result", out JsonElement resultProp)
                && resultProp.TryGetProperty("tools", out JsonElement toolsArray)
                && toolsArray.ValueKind == JsonValueKind.Array)
            {
                foreach (JsonElement tool in toolsArray.EnumerateArray())
                {
                    if (tool.TryGetProperty("name", out JsonElement nameProp))
                    {
                        string? name = nameProp.GetString();
                        if (!string.IsNullOrWhiteSpace(name))
                        {
                            names.Add(name);
                        }
                    }
                }
            }
        }
        catch (JsonException)
        {
            // Ignore malformed JSON.
        }

        return names;
    }
}
