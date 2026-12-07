// Copyright (c) ShuaiHua Du. All rights reserved.

using System.Diagnostics;
using System.Text;
using System.Text.Json;
using PeonyAI.Abstractions.Extensions;
using PeonyAI.Abstractions.Processes;

namespace PeonyAI.Extensions;

/// <summary>
/// 负责测试本机 Stdio 或远程 HTTP MCP 服务的连通性并探测其公开的工具列表。
/// </summary>
/// <param name="httpClientFactory">HTTP 客户端工厂。</param>
public sealed class McpClientManager(IHttpClientFactory httpClientFactory)
{
    private const string InitializePayload =
        """{"jsonrpc":"2.0","id":1,"method":"initialize","params":{"protocolVersion":"2024-11-05","capabilities":{},"clientInfo":{"name":"PeonyAI","version":"0.1.0"}}}""";

    private const string InitializedNotification =
        """{"jsonrpc":"2.0","method":"notifications/initialized","params":{}}""";

    private const string ToolsListPayload =
        """{"jsonrpc":"2.0","id":2,"method":"tools/list","params":{}}""";

    /// <summary>
    /// 对指定 MCP 服务执行一次握手与 `tools/list` 探测。
    /// </summary>
    /// <param name="server">MCP 服务定义。</param>
    /// <param name="cancellationToken">取消令牌。</param>
    /// <returns>连通性测试与探测到的工具列表。</returns>
    public async Task<McpTestResult> TestServerAsync(
        McpServerDefinition server,
        CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(server);
        using CancellationTokenSource timeoutCts = CancellationTokenSource.CreateLinkedTokenSource(cancellationToken);
        timeoutCts.CancelAfter(TimeSpan.FromSeconds(15));

        return server.TransportType == McpTransportType.Http
            ? await this.TestHttpServerAsync(server.Endpoint, timeoutCts.Token).ConfigureAwait(false)
            : await TestStdioServerAsync(server.Endpoint, timeoutCts.Token).ConfigureAwait(false);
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

    private async Task<McpTestResult> TestHttpServerAsync(string endpoint, CancellationToken cancellationToken)
    {
        try
        {
            HttpClient client = httpClientFactory.CreateClient("mcp-http");
            using StringContent initContent = new(InitializePayload, Encoding.UTF8, "application/json");
            using HttpResponseMessage initResp = await client.PostAsync(new Uri(endpoint), initContent, cancellationToken).ConfigureAwait(false);
            if (!initResp.IsSuccessStatusCode)
            {
                return new McpTestResult(false, $"HTTP {(int)initResp.StatusCode} from {endpoint}", []);
            }

            using StringContent listContent = new(ToolsListPayload, Encoding.UTF8, "application/json");
            using HttpResponseMessage listResp = await client.PostAsync(new Uri(endpoint), listContent, cancellationToken).ConfigureAwait(false);
            string body = await listResp.Content.ReadAsStringAsync(cancellationToken).ConfigureAwait(false);
            IReadOnlyList<string> tools = ExtractToolNames(body);
            return new McpTestResult(true, $"Connected ({tools.Count} tools)", tools);
        }
        catch (Exception ex)
        {
            return new McpTestResult(false, ex.Message, []);
        }
    }

    private static async Task<McpTestResult> TestStdioServerAsync(string commandLine, CancellationToken cancellationToken)
    {
        IReadOnlyList<string> parts = SplitCommandLine(commandLine);
        if (parts.Count == 0)
        {
            return new McpTestResult(false, "MCP command line is empty.", []);
        }

        try
        {
            string executable = ExternalCliProcessRunner.ResolveExecutable(parts[0]);
            ProcessStartInfo startInfo = new()
            {
                FileName = executable,
                RedirectStandardInput = true,
                RedirectStandardOutput = true,
                RedirectStandardError = true,
                UseShellExecute = false,
                CreateNoWindow = true,
                StandardInputEncoding = Encoding.UTF8,
                StandardOutputEncoding = Encoding.UTF8,
            };

            for (int i = 1; i < parts.Count; i++)
            {
                startInfo.ArgumentList.Add(parts[i]);
            }

            using Process? process = Process.Start(startInfo);
            if (process is null)
            {
                return new McpTestResult(false, $"Failed to start '{parts[0]}'.", []);
            }

            await using CancellationTokenRegistration registration = cancellationToken.Register(() => ExternalCliProcessRunner.TryKillProcessTree(process));

            try
            {
                await process.StandardInput.WriteLineAsync(InitializePayload.AsMemory(), cancellationToken).ConfigureAwait(false);
                await process.StandardInput.FlushAsync(cancellationToken).ConfigureAwait(false);

                string? initLine = await ReadJsonLineByIdAsync(process.StandardOutput, 1, cancellationToken).ConfigureAwait(false);
                if (initLine is null)
                {
                    return new McpTestResult(false, "MCP server closed without responding to initialize.", []);
                }

                await process.StandardInput.WriteLineAsync(InitializedNotification.AsMemory(), cancellationToken).ConfigureAwait(false);
                await process.StandardInput.WriteLineAsync(ToolsListPayload.AsMemory(), cancellationToken).ConfigureAwait(false);
                await process.StandardInput.FlushAsync(cancellationToken).ConfigureAwait(false);

                string? toolsLine = await ReadJsonLineByIdAsync(process.StandardOutput, 2, cancellationToken).ConfigureAwait(false);
                IReadOnlyList<string> tools = toolsLine is null ? [] : ExtractToolNames(toolsLine);
                return new McpTestResult(true, $"Connected ({tools.Count} tools)", tools);
            }
            finally
            {
                ExternalCliProcessRunner.TryKillProcessTree(process);
            }
        }
        catch (Exception ex)
        {
            return new McpTestResult(false, ex.Message, []);
        }
    }

    private static async Task<string?> ReadJsonLineByIdAsync(StreamReader reader, int expectedId, CancellationToken cancellationToken)
    {
        for (int attempt = 0; attempt < 40; attempt++)
        {
            string? line = await reader.ReadLineAsync(cancellationToken).ConfigureAwait(false);
            if (line is null)
            {
                return null;
            }

            if (string.IsNullOrWhiteSpace(line) || !line.TrimStart().StartsWith('{'))
            {
                continue;
            }

            try
            {
                using JsonDocument doc = JsonDocument.Parse(line);
                if (doc.RootElement.TryGetProperty("id", out JsonElement idProp)
                    && idProp.ValueKind == JsonValueKind.Number
                    && idProp.TryGetInt32(out int id)
                    && id == expectedId)
                {
                    return line;
                }
            }
            catch (JsonException)
            {
                // Skip non-JSON log lines.
            }
        }

        return null;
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
