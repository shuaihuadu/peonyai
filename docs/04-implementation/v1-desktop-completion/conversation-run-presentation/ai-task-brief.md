---
id: v1-desktop-conversation-run-presentation
title: 对话执行体验
document_type: task-brief
status: draft
authors:
  - name: GitHub Copilot
    role: agent
reviewers: []
created: 2026-12-24
updated: 2026-12-24
---

<!-- markdownlint-disable MD025 -->

# 对话执行体验 · AI 任务简报

## 1. 目标与依据

- 在当前对话看见运行、计划和工具进度；每轮成功结束后可回看本轮完成时间、耗时、模型与用量。
- 依据：[实施范围和复用清单](../scope.md#拟议决策对话执行体验)、[统一事件与桌面设计](../../../03-detailed-design/detailed-design.md)、[桌面原型](../../../../prototypes/ui/README.md)。保留已实现的停止入口、草稿、原始回复和重新生成行为。

## 2. 修改范围

- 桌面：`src/app/desktop/src/views/home-view.tsx`、`task-conversation.ts` 及新增的对话进度展示组件；复用 `components/ui/loading.tsx`。按需调整 `styles/app.css`、`shared/i18n/resources.ts`、`shared/network/host-client.ts`，扩展现有对话和布局测试。
- 宿主：`src/core/PeonyAI.Abstractions/Core/Agents/AgentEvents/`、`src/core/PeonyAI/Tasks/TaskExecutionCoordinator.cs`、`src/core/PeonyAI/Agents/PeonyAgentAdapter.cs` 及工作区待办工具；`src/core/PeonyAI.AgentClientProtocol/AcpAgentAdapter.cs` 的计划与工具事件映射。相关 MSTest 使用 `tests/PeonyAI.Tests/` 的受控适配器、模型和 API 测试。
- 外部工具事件：`src/core/integrated-agent/PeonyAI.Codex/CodexAgentAdapter.cs` 与 `src/core/integrated-agent/PeonyAI.GithubCopilot/GithubCopilotAgentAdapter.cs` 只补已有原生调用标识与状态的映射，不读取工具输出。
- 不改持久化结构、外部启动参数、审批、文件工具权限、Agent 原生会话、纯文本执行能力及 Electron 安全边界。不展示隐藏思考、原始工具参数、环境变量或未脱敏的工具输出；不以步骤标题推断命令、权限或成功状态。
- **编码前必读**：[项目职责与依赖边界](../../../../AGENTS.md)、[项目总指令](../../../../.github/copilot-instructions.md)、[karpathy-guidelines](../../../../.github/skills/karpathy-guidelines/SKILL.md)、[C# 规范](../../../../.github/instructions/csharp.instructions.md)、[.NET 测试规范](../../../../.github/instructions/dotnet-testing.instructions.md)及[桌面端规范](../../../../.github/instructions/desktop.instructions.md)。新增变更路径前先核对适用规则，并补充本节。

## 3. 实施步骤与验证

| 步骤 | 实现要求与位置 | 对应验证 |
| --- | --- | --- |
| 1 | 输入区上方复用小号 `Loading`，与现有运行、等待确认、停止及重生成状态共用同一判断。工具沿用消息时间线；已识别的工具显示图标，可靠的同一调用更新为一行，成功默认收起，失败与审批保持可见。未知或历史步骤保留现有显示。 | Electron 覆盖首个文本前、连续输出、切换会话、取消与结束；覆盖工具运行、完成、失败、展开和窄窗口，以及减少动态效果。 |
| 2 | 在统一事件中传递计划快照，包含条目文字和状态。ACP 转换 `plan`，内置与应用内自定义工作区 Agent 通过只更新本轮清单的工具提供；不引入运行时文件或网络访问。清除只作用于本地当前清单版本。 | 受控用例验证更新、空清单、未知状态和不同轮次隔离；Electron 验证折叠、清除、新清单重现和切换对话不串数据。 |
| 3 | 保留 `RunCompletedEvent` 现有契约，按需增加可选完成信息。宿主负责记录本轮完成时刻和耗时，适配器负责提供所选或实际报告的模型、可核对的用量。工作区多次调用按明确的用量语义汇总；不了解是否累计时不相加。桌面按轮次显示并随事件回放，不从浏览器计时或读取当前模型设置回填历史。 | 受控模型验证有用量、缺失、零值及多次上报；验证普通追问与备选回复的元数据互不串联，刷新后不变，取消和失败不显示成功摘要。 |

## 4. 验收与待确认

- 先运行触及路径的 MSTest 聚焦用例和 Electron 对话用例，再运行解决方案构建、桌面构建、lint、Vitest 与相关回归。使用临时库和受控提供方，不调用真实付费模型或用户数据库。
- 待确认：首版不要求所有外部运行时都能返回待办、模型和 Token；缺字段标为「未提供」。待办清除不是编辑 Agent 计划，也不写新持久化记录。已确认后再编码。
- 完成后同步需求与详细设计，在[现有实施记录](../implementation-record.md)写入实际结果和有待验证的运行时。
