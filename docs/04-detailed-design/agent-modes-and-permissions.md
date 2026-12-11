---
id: agent-modes-and-permissions
title: 智能体工作模式与权限模型设计
document_type: detailed-design
status: draft
authors: []
reviewers: []
created:
updated: 2026-12-11
---

<!-- markdownlint-disable MD025 -->
<!-- markdownlint-configure-file {"MD033": {"allowed_elements": ["br"]}} -->

# 智能体工作模式与权限模型设计

> **状态说明**：本文档处于 `draft` 状态，待 Owner 评审确认后再进入代码实施。所有 `status` / `reviewers` 字段由 Owner 人工确认。

依据：[需求说明](../01-requirements/requirements.md)、[架构设计](../03-architecture/architecture.md)、[详细设计](detailed-design.md)。

## 1. 背景与问题

Peony AI 当前在 `PeonyAI.Abstractions` 中使用单一枚举 `AgentExecutionMode`（`PlanOnly`、`AskBeforeEdit`、`AutoHandle`）统一表达所有智能体的执行与权限行为。随着三类智能体（`PeonyAgent`、`UserDefinedAgent`、`IntegratedAgent`）逐步落地，单一三档枚举暴露出三个结构性问题：

1. **混杂了两个正交维度**：
   - **工作模式（软约束）**：决定智能体如何推进任务（例如先澄清需求、拆解方案并等待确认，还是直接自主执行）。Microsoft Agent Framework（MAF）内置的 `HarnessAgent` 通过 `AgentModeProvider` 原生提供了 `"plan"` 与 `"execute"` 两种工作模式。
   - **权限/审批模式（硬约束）**：决定智能体能否读写文件、执行命令，以及修改前是否必须经过用户确认或沙箱限制。
2. **各外部集成智能体的原生权限模型差异显著**：
   - **Codex**：两维组合 `approvalPolicy`（`on-request` / `never`）× `sandbox`（`read-only` / `workspace-write` / `danger-full-access`），面向用户表现为「请求批准 / 自动批准 / 完全权限」。
   - **Claude Code**：`--permission-mode` 支持 `plan` / `default` / `acceptEdits` / `dontAsk` / `bypassPermissions`。
   - **GitHub Copilot**：`Default Permission` / `Allow All` / `Autopilot`。
   - **Google Antigravity（ACP）**：协议支持动态 `modes` 与 `session/set_mode`，以及反向权限回调。
   - **Pi Agent**：非交互式 CLI 透传，不支持细粒度审批回调。
3. **前端选项与底层能力脱节**：当前桌面端对所有智能体展示相同的三档切换，导致不支持审批的运行时（如 Pi Agent）仍可选择 `AskBeforeEdit`，而支持高阶原生模式的运行时（如 Codex 完全权限、Copilot Autopilot）无法完整发挥能力。

## 2. 设计目标与非目标

### 2.1 设计目标

- **双维正交建模**：将「工作模式（`AgentWorkMode`）」与「权限档位（`AgentPermissionMode`）」清晰分离，避免概念纠缠。
- **充分利用 MAF 原生能力**：为 `PeonyAgent` 与 `UserDefinedAgent` 启用 MAF `HarnessAgent` 的 `AgentModeProvider`（`plan` / `execute`），并与工具风险分级 + `IApprovalPolicy` + `FileGuardService` 形成硬安全闭环。
- **适配器自声明能力**：由每个 `IAgentAdapter` 通过 `AgentDescriptor` 显式声明自己是否支持规划模式以及支持的权限选项列表，消除“前端可选但底层不支持”的假象。
- **终端用户极简体验**：桌面端根据当前选中的智能体动态收敛控件，不暴露底层 CLI 术语；高风险档位显式标识；定时任务继续使用统一语义，免除复杂配置。
- **平滑兼容**：保证已有本地 SQLite `tasks` 表数据与旧版请求平滑兼容。

### 2.2 非目标

- 不在 v1 中引入多用户 RBAC 或企业级策略下发。
- 不为每个外部 CLI 单独手写一套专属前端表单；所有智能体共享统一的元数据驱动渲染机制。
- 不改变绑定文件夹的默认安全边界与文件自动备份恢复机制。

## 3. 总体架构

```mermaid
flowchart TB
    subgraph UI["桌面端 / 定时任务"]
        PICK["输入框模式区<br/>按 Descriptor 动态渲染"]
        SCH["定时任务调度器<br/>固定 Execute + AutoHandle"]
    end

    subgraph CONTRACT["PeonyAI.Abstractions（纯契约层）"]
        DESC["AgentDescriptor<br/>SupportsPlanMode + PermissionOptions[]"]
        REQ["AgentRunRequest<br/>WorkMode + PermissionMode + NativePermissionModeId?"]
        POLICY["IApprovalPolicy + ToolRiskLevel"]
    end

    subgraph ADAPTERS["各智能体运行时"]
        PEONY["PeonyAgent / UserDefinedAgent<br/>MAF AgentModeProvider (plan/execute)<br/>+ 工具过滤 + FileGuardService"]
        CODEX["Codex<br/>sandbox × approvalPolicy"]
        CLAUDE["Claude Code<br/>--permission-mode"]
        COPILOT["GitHub Copilot<br/>PermissionHandler / Autopilot"]
        ACP["Antigravity (ACP)<br/>session/set_mode + 权限回调"]
        PI["Pi Agent<br/>仅默认模式"]
    end

    DESC --> PICK
    PICK --> REQ
    SCH --> REQ
    REQ --> PEONY
    REQ --> CODEX
    REQ --> CLAUDE
    REQ --> COPILOT
    REQ --> ACP
    REQ --> PI
    PEONY --> POLICY
    CODEX --> POLICY
    COPILOT --> POLICY
    ACP --> POLICY
```

## 4. 核心契约设计（`PeonyAI.Abstractions`）

### 4.1 工作模式：`AgentWorkMode`

用于描述智能体的**工作流程形态**（软约束 + 协同工具过滤）：

```csharp
namespace PeonyAI;

/// <summary>
/// 表示智能体处理任务的工作模式。
/// </summary>
public enum AgentWorkMode
{
    /// <summary>
    /// 规划模式：先分析需求、拆解步骤、向用户澄清并输出方案，不直接执行写入或修改操作。
    /// </summary>
    Plan = 0,

    /// <summary>
    /// 执行模式：在当前权限档位允许的范围内直接推进任务并交付结果。
    /// </summary>
    Execute = 1,
}
```

### 4.2 权限档位：`AgentPermissionMode`

用于描述智能体在执行期间的**统一安全权限阶梯**（由低到高）：

```csharp
namespace PeonyAI;

/// <summary>
/// 表示智能体执行操作时的统一权限与审批档位。
/// </summary>
public enum AgentPermissionMode
{
    /// <summary>
    /// 只读权限：仅允许读取与分析，禁止任何文件修改或命令执行。
    /// </summary>
    ReadOnly = 0,

    /// <summary>
    /// 改动前确认：读取自动放行，修改文件或执行受控操作前挂起等待用户审批（默认）。
    /// </summary>
    AskBeforeEdit = 1,

    /// <summary>
    /// 工作区自动代办：绑定文件夹内的修改自动放行并强制保留备份快照，仍受目录边界保护。
    /// </summary>
    AutoHandle = 2,

    /// <summary>
    /// 完全权限：跳过确认并放宽沙箱限制（高风险，仅对支持该档位的运行时显式开启）。
    /// </summary>
    FullAccess = 3,
}
```

### 4.3 适配器自声明权限选项：`AgentPermissionOption`

挂在 `AgentDescriptor` 上，允许各运行时声明自己真正支持的模式、展示文案与原生标识：

```csharp
namespace PeonyAI;

/// <summary>
/// 描述单个智能体运行时所支持的一项权限档位选项。
/// </summary>
/// <param name="Id">获取该运行时内部的原生权限模式标识（如 <c>default</c>、<c>acceptEdits</c>、<c>full-access</c>）。</param>
/// <param name="BaseMode">获取映射到的统一权限档位。</param>
/// <param name="DisplayName">获取面向用户的简短展示名称。</param>
/// <param name="Description">获取权限范围说明。</param>
/// <param name="IsHighRisk">获取是否属于高风险权限（用于界面风险警示）。</param>
public sealed record AgentPermissionOption(
    string Id,
    AgentPermissionMode BaseMode,
    string DisplayName,
    string Description,
    bool IsHighRisk = false);
```

对应扩展 `AgentCapabilities` 或 `AgentDescriptor`：

- `AgentCapabilities` 新增 `bool SupportsPlanMode`（声明是否支持独立的 `Plan` / `Execute` 切换）。
- `AgentDescriptor` 新增 `IReadOnlyList<AgentPermissionOption> PermissionOptions`（为空时默认回退到标准选项）。

### 4.4 工具风险分级：`ToolRiskLevel`

用于 `PeonyAgent`、`UserDefinedAgent` 以及未来内置 Tools / MCP 工具的统一审批矩阵：

```csharp
namespace PeonyAI;

/// <summary>
/// 表示工具调用的风险等级。
/// </summary>
public enum ToolRiskLevel
{
    /// <summary>只读查询，无副作用（如列目录、读文件）。</summary>
    ReadOnly = 0,

    /// <summary>绑定工作区文件夹内的写入或删除操作，支持备份与一键恢复。</summary>
    WorkspaceWrite = 1,

    /// <summary>系统级命令执行、跨目录访问或有副作用的外部调用。</summary>
    SystemOrExternal = 2,
}
```

### 4.5 执行请求契约：`AgentRunRequest`

在 `AgentRunRequest` 中同时携带统一语义与可选原生模式覆盖：

- `AgentWorkMode WorkMode`（默认 `AgentWorkMode.Execute`）
- `AgentPermissionMode PermissionMode`（默认 `AgentPermissionMode.AskBeforeEdit`）
- `string? NativePermissionModeId = null`（当用户在前端选择了特定运行时的原生档位时精确透传）

## 5. `PeonyAgent` 与 `UserDefinedAgent` 设计

`PeonyAgent` 与 `UserDefinedAgent` 共享基于 MAF `HarnessAgent` 的内置执行引擎，应作为整套模型的标准参考实现。

### 5.1 启用 MAF `AgentModeProvider`

- 在 `PeonyAgentAdapter` 中将 `HarnessAgentOptions.DisableAgentModeProvider` 设为 `false`，并配置 `AgentModeProviderOptions`：
  - `DefaultMode` 根据 `request.WorkMode` 映射为 `"plan"` 或 `"execute"`。
    - 设 `DisableModeSetTool = true`，由 Peony AI 前端按钮显式控制模式切换，避免模型在未经用户确认时自行切换。
- 保留 `DisableFileMemory = true`、`DisableWebSearch = true`、`DisableAgentSkillsProvider = true`，确保文件边界与技能管理仍统一由 Peony AI 控制。

### 5.2 工具过滤与审批矩阵

| `WorkMode`    | `PermissionMode`            | `ReadOnly` 工具 | `WorkspaceWrite` 工具                       | `SystemOrExternal` 工具（未来） |
| ------------- | --------------------------- | --------------- | ------------------------------------------- | ------------------------------- |
| **`Plan`**    | 任意（强制兜底 `ReadOnly`） | 暴露并允许      | **不向模型注册** / 调用即拒绝               | **不向模型注册** / 调用即拒绝   |
| **`Execute`** | `ReadOnly`                  | 暴露并允许      | 不暴露 / 拒绝                               | 不暴露 / 拒绝                   |
| **`Execute`** | `AskBeforeEdit`             | 暴露并允许      | 弹窗审批（支持本次 / 本会话）+ 自动备份     | 弹窗审批                        |
| **`Execute`** | `AutoHandle`                | 暴露并允许      | 自动放行 + **强制 `FileGuardService` 备份** | 弹窗审批（安全兜底）            |

> **关键改进**：在 `Plan` 或 `ReadOnly` 模式下，`PeonyFolderTools.CreateTools()` 直接不向模型注册 `write_text_file` 与 `delete_file`，避免模型尝试调用后收到拒绝再反复道歉，节省 Token 且体验更干净。

内置智能体最高开放到 `AutoHandle`，不预留 `FullAccess` 档位。

## 6. 外部集成智能体（`IntegratedAgent`）映射表

| 智能体                                | `SupportsPlanMode`                   | 声明的 `PermissionOptions`                                                                                                                                | 底层协议 / CLI 映射                                                                                                                                                                                                                                                        |
| ------------------------------------- | ------------------------------------ | --------------------------------------------------------------------------------------------------------------------------------------------------------- | -------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------- |
| **`PeonyAgent` / `UserDefinedAgent`** | `true`                               | `ask`（改动前确认，`AskBeforeEdit`）<br>`auto`（自动代办，`AutoHandle`）                                                                                  | MAF `AgentModeProvider`（`plan`/`execute`）+ `PeonyFolderTools` 过滤 + `IApprovalPolicy` + `FileGuardService`                                                                                                                                                              |
| **Codex**                             | `true`                               | `on-request`（请求批准，`AskBeforeEdit`）<br>`workspace-auto`（自动批准，`AutoHandle`）<br>`full-access`（完全权限，`FullAccess`，`IsHighRisk=true`）     | `Plan` → `sandbox=read-only, approvalPolicy=on-request`<br>`on-request` → `sandbox=workspace-write, approvalPolicy=on-request`<br>`workspace-auto` → `sandbox=workspace-write, approvalPolicy=never`<br>`full-access` → `sandbox=danger-full-access, approvalPolicy=never` |
| **Claude Code**                       | `true`                               | `default`（默认确认，`AskBeforeEdit`）<br>`acceptEdits`（自动接受编辑，`AutoHandle`）<br>`bypassPermissions`（跳过确认，`FullAccess`，`IsHighRisk=true`） | `Plan` → `--permission-mode plan`<br>其余直接传递 `--permission-mode {nativeId}`                                                                                                                                                                                           |
| **GitHub Copilot**                    | `false`（待 SDK 原生 Plan 模式确认） | `default`（Default Permission，`AskBeforeEdit`）<br>`allow-all`（Allow All，`AutoHandle`）<br>`autopilot`（Autopilot，`FullAccess`，`IsHighRisk=true`）   | 映射 SDK `PermissionHandler` 策略与会话执行选项                                                                                                                                                                                                                            |
| **Google Antigravity（ACP）**         | `true`                               | `ask`（操作前确认，`AskBeforeEdit`）<br>`auto`（自动放行，`AutoHandle`）                                                                                  | `Plan` → 关闭 `clientCapabilities.fs.writeTextFile` 并拒绝写权限回调；`Execute` 按 `IApprovalPolicy` 响应 `session/request_permission`                                                                                                                                     |
| **Pi Agent**                          | `false`                              | `default`（默认运行，`AutoHandle`）                                                                                                                       | 保持非交互 CLI 执行，前端不展示无意义的审批选项                                                                                                                                                                                                                            |

## 7. 桌面端交互与展示规范

```mermaid
flowchart LR
    SELECT["用户切换 Agent"] --> READ["读取 Descriptor:<br/>SupportsPlanMode + PermissionOptions"]
    READ --> PLAN{"SupportsPlanMode?"}
    PLAN -->|是| SHOW_WORK["显示「规划 / 执行」轻量切换"]
    PLAN -->|否| HIDE_WORK["隐藏工作模式切换（默认 Execute）"]
    READ --> PERM{"PermissionOptions.length > 1?"}
    PERM -->|是| SHOW_PERM["显示权限下拉框<br/>（高风险项带警示标识）"]
    PERM -->|否| HIDE_PERM["仅显示静态只读标签或隐藏"]
```

1. **输入框底部栏保持克制**：
   - 仅当 `SupportsPlanMode == true` 时显示「规划 / 执行」切换。
   - 权限下拉框直接渲染当前 Agent 的 `PermissionOptions`，选中 `IsHighRisk == true` 的档位时展示醒目警示色。
   - 当切换为「规划」模式时，权限下拉框置灰并提示“当前为规划模式，不会修改文件”。
2. **跨 Agent 切换时的模式迁移**：
   - 用户从 Agent A 切换到 Agent B 时，优先按 `BaseMode` 匹配 Agent B 中对应的 `PermissionOption`；若无匹配则回退到 Agent B 的默认选项（通常是 `AskBeforeEdit` 或首项）。
3. **定时任务**：
   - 定时任务面向无人值守执行，后端固定使用 `AgentWorkMode.Execute` + `AgentPermissionMode.AutoHandle`，不在定时任务表单中暴露高风险 `FullAccess`。

## 8. 持久化与直接替换方案

- **领域与 HTTP 契约直接一步替换**：
  - 移除 `AgentExecutionMode`，前后端、测试与请求/响应 DTO 统一替换为 `AgentWorkMode`（`workMode`）、`AgentPermissionMode`（`permissionMode`）及可选的 `NativePermissionModeId`（`nativePermissionModeId`），不保留 `executionMode` 兼容字段。
- **SQLite `tasks` 表平滑升级**：
  - `tasks` 表新增 `work_mode`、`permission_mode`、`native_permission_mode_id` 列（对已有本地数据库通过幂等 `ALTER TABLE` 补列，读取旧记录时按既有 `execution_mode` 列做一次性兜底回退映射：`PlanOnly` → `Plan` + `ReadOnly`、`AskBeforeEdit` → `Execute` + `AskBeforeEdit`、`AutoHandle` → `Execute` + `AutoHandle`，避免破坏用户本地历史任务）。

## 9. 分阶段实施计划

1. **阶段 A（双维契约与 `PeonyAgent` 激活 MAF 原生模式）**：
   - 在 `PeonyAI.Abstractions/Agents/` 新增 `AgentWorkMode`、`AgentPermissionMode`、`AgentPermissionOption`、`ToolRiskLevel`，移除 `AgentExecutionMode`；
   - 更新 `AgentCapabilities`、`AgentDescriptor`、`AgentRunRequest`、`TaskRecord` 与 `IApprovalPolicy`；
   - 启用 `HarnessAgent` 的 `AgentModeProvider`（`DisableModeSetTool = true`，严格由用户按钮控制）；
   - 在 `PeonyFolderTools` 中实现 `Plan` / `ReadOnly` 下不向模型注册写/删工具。
2. **阶段 B（外部适配器自声明与全量映射）**：
   - 逐一补齐 Codex（含 `full-access`）、Claude Code（含 `bypassPermissions`）、GitHub Copilot（含 `autopilot`）、Antigravity（ACP）、Pi Agent 的 `SupportsPlanMode`、`PermissionOptions` 声明与原生映射。
3. **阶段 C（SQLite 列升级、WebApi 与桌面端动态渲染）**：
   - `PeonySqliteStore`、`CreateTaskRequest`、`TaskService`、`ScheduleExecutor` 同步切换为 `WorkMode` + `PermissionMode` + `NativePermissionModeId`；
   - 桌面端输入框改为读取 `descriptor` 动态渲染「规划 / 执行」切换与权限档位下拉框（`IsHighRisk` 项带醒目警示样式），同步中英文双语文案（`resources.ts`）；
   - 补齐后端单元测试与桌面端构建验证。

## 10. Owner 决策记录

1. **高风险 `FullAccess`（完全权限）**：**本轮开放（带风险警示）** — 对 Codex（`danger-full-access`）、Claude Code（`bypassPermissions`）、GitHub Copilot（`Autopilot`）开放并标红提示；`PeonyAgent` / `UserDefinedAgent` 最高开放到 `AutoHandle`。
2. **MAF `mode_set` 工具控制权**：**仅由用户按钮切换** — `PeonyAgentAdapter` 固定设置 `DisableModeSetTool = true`，不允许模型自行切出 `Plan` 模式。
3. **旧枚举 `AgentExecutionMode` 过渡策略**：**直接一步替换** — 前后端与测试全量替换为 `AgentWorkMode` + `AgentPermissionMode`，不保留 `executionMode` 兼容字段（仅 SQLite 读取旧历史行时做内部回退兼容）。
