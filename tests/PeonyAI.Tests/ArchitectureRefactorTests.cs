// Copyright (c) ShuaiHua Du. All rights reserved.

using Microsoft.Extensions.Logging;

namespace PeonyAI.Tests;

/// <summary>
/// 验证架构重构引入的横切安全策略、协议 ID 归一化、策略注册表与扩展点行为。
/// </summary>
[TestClass]
public sealed class ArchitectureRefactorTests
{
    /// <summary>
    /// 验证默认审批策略在缺失审批代理时遵循安全默认拒绝，避免敏感操作静默放行。
    /// </summary>
    [TestMethod]
    public async Task DefaultApprovalPolicy_DeniesWhenBrokerIsMissingInAskBeforeEditModeAsync()
    {
        // Arrange
        DefaultApprovalPolicy policy = new(approvalBroker: null);
        ApprovalRequest request = new(Guid.CreateVersion7(), Guid.CreateVersion7(), "Write", "Desc", "preview");

        // Act
        ApprovalDecision askDecision = await policy.EvaluateAsync(AgentExecutionMode.AskBeforeEdit, request);
        ApprovalDecision planDecision = await policy.EvaluateAsync(AgentExecutionMode.PlanOnly, request);
        ApprovalDecision autoDecision = await policy.EvaluateAsync(AgentExecutionMode.AutoHandle, request);

        // Assert
        Assert.AreEqual(ApprovalAction.Deny, askDecision.Action);
        Assert.AreEqual(ApprovalAction.Deny, planDecision.Action);
        Assert.AreEqual(ApprovalAction.AllowOnce, autoDecision.Action);
    }

    /// <summary>
    /// 验证工作区路径守卫拒绝指向工作区外部的符号链接，防止符号链接逃逸。
    /// </summary>
    [TestMethod]
    public void WorkspacePathGuard_BlocksSymlinkEscapingBoundFolder()
    {
        // Arrange
        string root = Path.Combine(Path.GetTempPath(), $"peony-guard-{Guid.CreateVersion7():N}");
        string workspaceDir = Path.Combine(root, "workspace");
        string outsideDir = Path.Combine(root, "outside");
        Directory.CreateDirectory(workspaceDir);
        Directory.CreateDirectory(outsideDir);
        string secretFile = Path.Combine(outsideDir, "secret.txt");
        File.WriteAllText(secretFile, "top-secret");

        string linkPath = Path.Combine(workspaceDir, "escape.txt");
        try
        {
            try
            {
                File.CreateSymbolicLink(linkPath, secretFile);
            }
            catch (Exception)
            {
                Assert.Inconclusive("Symbolic links are not permitted in the current test environment.");
            }

            // Act & Assert
            Assert.IsFalse(WorkspacePathGuard.IsInsideFolder(workspaceDir, linkPath));
            Assert.ThrowsExactly<UnauthorizedAccessException>(() => WorkspacePathGuard.ResolveSafePath(workspaceDir, "escape.txt"));
        }
        finally
        {
            if (Directory.Exists(root))
            {
                Directory.Delete(root, recursive: true);
            }
        }
    }

    /// <summary>
    /// 验证 JSON-RPC 消息解析同时支持数字与字符串 ID 并正确区分类型。
    /// </summary>
    [TestMethod]
    public void JsonRpcMessage_ParsesBothNumericAndStringIds()
    {
        // Arrange
        string numericResponse = """{"jsonrpc":"2.0","id":42,"result":{"ok":true}}""";
        string stringResponse = """{"jsonrpc":"2.0","id":"42","result":{"ok":true}}""";
        string serverRequest = """{"jsonrpc":"2.0","id":"req-1","method":"session/request_permission","params":{}}""";

        // Act
        JsonRpcMessage? numMsg = JsonRpcMessage.TryParse(numericResponse);
        JsonRpcMessage? strMsg = JsonRpcMessage.TryParse(stringResponse);
        JsonRpcMessage? reqMsg = JsonRpcMessage.TryParse(serverRequest);

        // Assert
        Assert.IsNotNull(numMsg);
        Assert.IsNotNull(strMsg);
        Assert.IsNotNull(reqMsg);
        Assert.IsTrue(numMsg.IsResponse);
        Assert.IsTrue(strMsg.IsResponse);
        Assert.AreNotEqual(numMsg.IdKey, strMsg.IdKey);
        Assert.AreEqual(JsonRpcMessage.FormatNumericIdKey(42), numMsg.IdKey);
        Assert.IsTrue(reqMsg.IsServerRequest);
        Assert.AreEqual("session/request_permission", reqMsg.Method);
    }

    /// <summary>
    /// 验证 <see cref="AgentRuntimeInstaller"/> 支持通过插件描述符与自定义安装策略扩展新运行时，无需修改核心代码。
    /// </summary>
    [TestMethod]
    [DataRow(true)]
    [DataRow(false)]
    public async Task AgentRuntimeInstaller_SupportsCustomDescriptorAndLogsStrategyResultAsync(bool installSucceeds)
    {
        // Arrange
        IntegratedAgentPackageDescriptor descriptor = new("custom-cli", "custom-kind", "custom-pkg", "custom-bin");
        FakeInstallerStrategy strategy = new(installSucceeds);
        McpClientTests.RecordingLogger<AgentRuntimeInstaller> logger = new();
        AgentRuntimeInstaller installer = new(
            descriptors: [descriptor],
            strategies: [strategy],
            logger: logger);

        // Act
        IntegratedAgentInstallResult installResult = await installer.InstallLatestAsync("custom-cli");
        AgentRegisterStatus status = new(
            new AgentDescriptor("custom-cli", "Custom", "Desc", AgentOrigin.External, "#000", new AgentCapabilities(true, true, false, false)),
            new AgentAvailability(true, "1.0.0", "Ready"));
        IReadOnlyDictionary<string, IntegratedAgentUpdateCheckResult> updates = await installer.CheckUpdatesAsync([status]);

        // Assert
        Assert.AreEqual(installSucceeds, installResult.Success);
        Assert.IsTrue(updates.ContainsKey("custom-cli"));
        Assert.IsTrue(updates["custom-cli"].HasUpdate);
        Assert.AreEqual("2.0.0", updates["custom-cli"].LatestVersion);
        (LogLevel level, string message, Exception? exception) = logger.Entries.Single();
        Assert.AreEqual(installSucceeds ? LogLevel.Information : LogLevel.Warning, level);
        StringAssert.Contains(message, descriptor.AgentId);
        Assert.DoesNotContain("Custom strategy details", message);
        Assert.IsNull(exception);
    }

    private sealed class FakeInstallerStrategy(bool installSucceeds) : IIntegratedAgentInstaller
    {
        public bool CanHandle(IntegratedAgentPackageDescriptor descriptor) =>
            string.Equals(descriptor.InstallKind, "custom-kind", StringComparison.OrdinalIgnoreCase);

        public Task<(IntegratedAgentInstallResult Result, string? InstalledExecutablePath)> InstallAsync(
            IntegratedAgentPackageDescriptor descriptor,
            CancellationToken cancellationToken = default)
        {
            return Task.FromResult<(IntegratedAgentInstallResult, string?)>(
                (new IntegratedAgentInstallResult(installSucceeds, descriptor.AgentId, "Custom strategy details."), null));
        }

        public Task<string?> FetchLatestVersionAsync(
            IntegratedAgentPackageDescriptor descriptor,
            CancellationToken cancellationToken = default)
        {
            return Task.FromResult<string?>("2.0.0");
        }
    }
}
