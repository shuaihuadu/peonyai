---
id: v1-desktop-conversation-workspace
title: 会话中切换工作目录
document_type: task-brief
status: draft
authors:
  - name: GitHub Copilot
    role: agent
reviewers: []
created: 2026-12-23
updated: 2026-12-23
---

# 会话中切换工作目录 · AI 任务简报

## 1. 目标与依据

- **目标**：所有 Agent 有无目录都能新建或继续对话，目录可在同一会话内反复选择、更换或清除。选择对下一轮生效，之前的消息、产物和文件变更不换归属。已实现内置路径；后续扩展 Codex、Claude Code、GitHub Copilot、Pi Agent 和 Google Antigravity。
- **依据**：[实施范围和复用清单](../scope.md#拟议决策会话中切换工作目录)、[多 Agent 任务执行与文件确认](../../../01-requirements/requirements.md#32-多-agent-任务执行与文件确认)。

## 2. 修改范围

- **核心与持久化**：`src/core/PeonyAI/Services/TaskService.cs`、`src/core/PeonyAI/Tasks/TaskExecutionCoordinator.cs`、`src/core/PeonyAI/Agents/PeonyAgentAdapter.cs` 保留每轮目录与对话历史；`src/core/PeonyAI/Workspace/FileGuardService.cs` 与 `src/core/PeonyAI/PeonyAIBuilderExtensions.cs` 记录文件变更归属。`src/core/PeonyAI.Abstractions/Core/` 定义任务详情与错误码。复用现有事件存储，无需迁移。
- **接口与桌面**：`src/webapi/PeonyAI.Api/Controllers/TasksController.cs` 及相邻任务请求与响应；`src/app/desktop/src/views/home-view.tsx`、`src/app/desktop/src/shared/network/`、`src/app/desktop/src/shared/i18n/` 及现有文件抽屉。测试位于 `tests/PeonyAI.Tests/` 和 `src/app/desktop/tests/agent-composer.spec.ts`。
- **外部适配**：`src/core/integrated-agent/PeonyAI.{Codex,ClaudeCode,GithubCopilot,PiAgent,Antigravity}/` 中的执行、权限与会话初始化代码；Antigravity 优先复用 `src/core/PeonyAI.AgentClientProtocol/`，共享层只改有直接证据需要的部分。外部会话标识继续由宿主管理，不改变既有关联的数据语义。
- **不做**：不迁移文件内容，不在运行中替换工作目录，不改变定时任务、登录机制或 Electron 权限。不将默认目录或临时目录伪装成无目录，不静默更换 Agent。不要求其它功能（例如重新生成或协作模式）在此任务一并对齐。
- **编码前必读**：[项目总指令](../../../../AGENTS.md)、[Copilot 规则](../../../../.github/copilot-instructions.md)、[karpathy-guidelines](../../../../.github/skills/karpathy-guidelines/SKILL.md)、[C# 规范](../../../../.github/instructions/csharp.instructions.md)、[.NET 测试规范](../../../../.github/instructions/dotnet-testing.instructions.md)、[桌面规范](../../../../.github/instructions/desktop.instructions.md)。新增路径前补读适用规则并更新范围。

## 3. 实施步骤与验证

| 步骤 | 实现要求 | 具体验证 |
| --- | --- | --- |
| 选择与执行 | 复用任务身份、历史和运行协调；宿主区分未传、显式无目录和显式目录 ID，拒绝无效目录。当前执行保留启动时的目录与权限。 | 首先用 SQLite 和受控模型验证同一任务按无目录、A、B、无目录依次运行；无目录轮次不注册工作区工具，切换中的运行仍用原目录。 |
| 历史文件 | 预览和恢复使用产生记录时的目录，并继续走文件路径校验。存量记录保留原目录，不能因后来换目录而重新解释相对路径。 | A、B 各放一个内容不同的同名文件；切换后验证原预览内容和实际恢复位置。若涉及迁移，在对应关系数据库验证旧数据。 |
| 桌面 | 复用目录菜单。确认选择后说明从下一轮生效；清除跨目录草稿附件，保留对话历史。界面中英双语。 | Electron 覆盖首轮无目录、连续切换、清除目录、重新打开历史、保存失败保留原选择和发送冲突保留正文。切换时正在回复的实际运行由宿主集成测试覆盖。 |
| 外部无目录 | 先核对五种运行时的正式配置和协议。无目录请求不带本地附件，不开启文件、命令、Skills、MCP 等本机能力，也不沿用有目录轮的目录权限。若运行时需要内部进程目录，须证明它不会变成可访问的用户工作区。 | 按 Agent 检查真实启动参数、工具能力和受控执行结果。只读模式仍可能读取文件，不算通过；协议样例通过也不等于验证了真实隔离。 |
| 外部续接 | 在安全兼容的目录和权限条件下保留原生会话；条件不兼容时，仅用原始文本历史接续，不发送旧附件或工具输出，不覆盖原会话历史。 | 每个适配器验证同一个任务依次无目录、A、B、无目录；核对切换前后模型能接续问题，正在执行的轮次不变，旧会话权限不会被继承。模拟宿主验证流程，已安装运行时另做实际验证。 |

## 4. 验收与交付

- 从任务与目录相关的 MSTest 聚焦用例开始，再运行桌面构建、lint 和 `agent-composer.spec.ts` 的聚焦 Electron 用例；共享契约或数据库变更按[实施细则](../../README.md#验证要求)追加验证。
- 用独立测试库和受控模型，不使用真实云端模型凭据或开发版用户数据。实际结果记入[桌面实施记录](../implementation-record.md)。

## 5. 风险与待确认项

- Owner 已确认五个外部 Agent 都纳入。Codex、Claude Code 和 GitHub Copilot 已有原生会话续接入口，但目前的调用不能证明续接能替换工作目录或清除旧权限。Pi Agent 与 Antigravity 按各自执行协议独立核对，不假设同一种续接策略适用。
- Owner 已确认：原生会话不能安全续接时，在同一 Peony AI 对话里用已有文本历史启动新原生会话，并告知原生状态未保留。已实现 A 到 B 的接续。无目录仍有阻塞：本机 Codex 的协议类型和特性列表仅证明可以关闭部分能力，Antigravity 的 ACP 帮助也未提供全局无工具模式。外部 Agent 暂不放开无目录入口，不把只读沙箱或默认目录当成纯文本验收通过。
- 运行中可修改下一轮选择，当前轮保持原目录。切回无目录不是撤销已发生的文件操作，历史产物仍属于原目录。
