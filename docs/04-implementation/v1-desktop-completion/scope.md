---
id: v1-desktop-completion
title: 首期桌面能力补齐
document_type: scope
status: draft
authors:
  - name: GitHub Copilot
    role: agent
reviewers: []
created: 2026-12-20
updated: 2026-12-20
---

# 首期桌面能力补齐 · 实施范围

## 1. 目标与依据

补齐[需求说明](../../01-requirements/requirements.md)、[架构设计](../../02-architecture/architecture.md)及[详细设计](../../03-detailed-design/detailed-design.md)中已识别的四项首期缺口。沿用当前 `dev` 分支，不改变发布流程。

## 2. 当前基线与复用

| 子任务 | 已有能力与复用方式 | 确需补齐 |
| --- | --- | --- |
| [任务成果](task-artifacts/ai-task-brief.md) | `TaskExecutionCoordinator` 已持久化成果事件；复用 `ITaskEventStore`、`IWorkspaceFileGuard`、主页抽屉与 Electron 打开文件通道 | 成果查询、文本和表格预览、受校验的打开路径、现有文件差异摘要展示 |
| [MCP 接入](mcp/ai-task-brief.md) | `McpService` 和 `IMcpServerRepository` 已保存和启停服务，`McpClientManager` 已提供探测入口；复用 `PeonyAgentAdapter` 的工具注入、现有审批机制及 MCP 管理页 | 按架构引入官方客户端、显示发现结果、把启用的工具接入内置执行路径 |
| [计划编辑](schedule-editing/ai-task-brief.md) | `ScheduleService.SaveAsync` 已支持按标识更新，定时任务页已有表单与列表 | 回填已有计划并按原标识保存 |
| [桌面双语](localization/ai-task-brief.md) | 已有 `resources.ts`、语言状态和时间格式化公共函数 | 将剩余固定界面文案接入双语资源 |

## 3. 范围及待确认边界

- 建议保留已有任务历史、定时计划、MCP 配置和客户端接口；不新增数据库表。旧任务没有成果事件时正常显示空态。已有远程 MCP URL 保持可用，不要求用户重新添加。
- 成果打开和预览仅限校验后的任务绑定目录内文件；预览有大小限制，不直接运行成果中的 HTML 或脚本。首期在应用内预览 Markdown、纯文本和 CSV，其他格式交给默认应用。
- MCP 调用先限内置 Peony 与应用内自定义 Agent 的交互任务。仅分析模式不开放调用；外部工具的副作用不因启用服务或选中「直接代办」而自动获准，复用任务审批。不改变外部 Agent 各自的 MCP 配置，不给无人值守计划自动调用外部工具。
- 不包含待评审的双维权限、原生连接器、新增内置工具清单、桌面任务分页、稳定发布或未经要求的 Git 提交与推送。

## 4. 完成条件

- 按成果、MCP、计划编辑、双语顺序完成；每项先运行简报中的聚焦检查，再推进下一项。
- 最终运行相关 .NET 构建和回归、桌面构建与 lint、相关 Vitest 与 Playwright；涉及原生打开时验证实际 Electron。跨平台实机验收单列证据，不以已有 Alpha 资产代替。
- 实施后在本目录记录实际验证结果、取舍和仍未验证的事项。
