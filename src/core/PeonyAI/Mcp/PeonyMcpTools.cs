// Copyright (c) ShuaiHua Du. All rights reserved.

using ModelContextProtocol.Client;

namespace PeonyAI;

/// <summary>为可交互的内置智能体执行注册受审批的 MCP 工具。</summary>
/// <param name="store">本地 MCP 配置仓储。</param>
/// <param name="manager">MCP 客户端管理器。</param>
/// <param name="broker">操作审批代理。</param>
public sealed class PeonyMcpTools(IMcpServerRepository store, McpClientManager manager, IApprovalBroker broker)
{
    internal async Task AddToolsAsync(AgentRunRequest request, IList<AITool> tools, PeonyMcpToolSession session,
        Action<AgentRunEvent> emit, CancellationToken cancellationToken)
    {
        if (!request.CanApproveMcpCalls || request.ExecutionMode == AgentExecutionMode.PlanOnly)
        {
            return;
        }

        IReadOnlyList<McpServerDefinition> servers = await store.ListMcpServersAsync(cancellationToken).ConfigureAwait(false);
        using CancellationTokenSource timeout = CancellationTokenSource.CreateLinkedTokenSource(cancellationToken);
        timeout.CancelAfter(TimeSpan.FromSeconds(15));
        int index = 0;
        foreach (McpServerDefinition server in servers.Where(server => server.Enabled))
        {
            if (timeout.IsCancellationRequested)
            {
                cancellationToken.ThrowIfCancellationRequested();
                break;
            }

            try
            {
                McpClient client = await manager.ConnectAsync(server, timeout.Token).ConfigureAwait(false);
                session.Clients.Add(client);
                IList<McpClientTool> discovered = await client.ListToolsAsync(cancellationToken: timeout.Token).ConfigureAwait(false);
                foreach (McpClientTool tool in discovered)
                {
                    tools.Add(new ApprovedTool($"mcp_{++index}", server.Name, tool, request.TaskId, broker, emit));
                }
            }
            catch (Exception) when (!cancellationToken.IsCancellationRequested)
            {
                emit(new StepUpdatedEvent($"mcp-{server.Id}", "MCP service unavailable", server.Name, true));
            }
        }
    }

    private sealed class ApprovedTool(string name, string server, McpClientTool tool, Guid taskId, IApprovalBroker broker, Action<AgentRunEvent> emit) : AIFunction
    {
        public override string Name => name;

        public override string Description => $"{server} / {tool.Name}: {tool.Description}";

        public override JsonElement JsonSchema => tool.JsonSchema;

        protected override async ValueTask<object?> InvokeCoreAsync(AIFunctionArguments arguments, CancellationToken cancellationToken)
        {
            cancellationToken.ThrowIfCancellationRequested();
            string preview = JsonSerializer.Serialize((IDictionary<string, object?>)arguments, JsonDefaults.Web);
            if (preview.Length > 16_384)
            {
                return "MCP parameters exceed the approval preview limit.";
            }

            ApprovalRequest request = new(Guid.CreateVersion7(), taskId, $"MCP: {server} / {tool.Name}",
                "This sends the following data to the MCP service and may modify external data. Approval applies to this call only.", preview);
            Task<ApprovalDecision> pending = broker.RequestApprovalAsync(request, cancellationToken);
            emit(new ApprovalRequiredEvent(request.ApprovalId, request.Title, request.Description, request.Preview)
            {
                SingleUse = true,
            });
            ApprovalDecision decision = await pending.ConfigureAwait(false);
            if (decision.Action is not (ApprovalAction.AllowOnce or ApprovalAction.AllowSession))
            {
                return "MCP operation declined by the user.";
            }

            cancellationToken.ThrowIfCancellationRequested();
            using CancellationTokenSource timeout = CancellationTokenSource.CreateLinkedTokenSource(cancellationToken);
            timeout.CancelAfter(TimeSpan.FromSeconds(30));
            return await tool.InvokeAsync(arguments, timeout.Token).ConfigureAwait(false);
        }
    }
}
