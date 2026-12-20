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

## 决策更新：自定义执行频率

- [计划编辑](schedule-editing/ai-task-brief.md)继续复用桌面端表单、`hostClient.saveSchedule` 和后端 `ScheduleCadenceMatcher`。仅新增重复方式、执行时间及按需显示的星期或日期选择，移除四个固定预设。
- 按全新数据处理，不专门兼容旧版频率格式，不迁移数据。新表单仍支持编辑计划，不改动时区、启停或执行历史的行为。此次不改变 API、数据库或调度算法，不增加间隔执行、多日组合或 Cron。

## 决策更新：结构化定时触发器

- 上一节仅描述早期的桌面改动。本轮用结构化 `trigger` 替换 `cadence`，支持一次、每天、每周多选、每月，以及从指定时刻起按分钟或小时重复。借鉴 [Windows 任务计划程序的触发器](https://learn.microsoft.com/en-us/windows/win32/taskschd/task-triggers)与操作分离的设计，不复刻界面、不依赖 Windows 服务。关闭期间错过的执行不补跑，间隔不因重启而重算。
- 复用 `ScheduleDefinition`、`ScheduleService`、现有计划路由、`IScheduleRepository`、`ScheduleRunnerService` 的共享轮询、`ScheduleExecutor`、`TimeZoneResolver`、桌面表单和双语资源。更换频率字段、到期匹配及相应表单控件，不改任务执行入口或历史记录结构。
- 按全新数据库设计，由 EF CLI 重新生成 SQLite、PostgreSQL、SQL Server 的 `InitialWorkspace`。不兼容旧开发数据，不自动删除本机数据库，也不执行原地迁移；验证使用独立测试库。
- 当前每个计划只绑定一个时间触发器，不加入多个触发器、Cron、事件触发、失败重试或并发策略。字段及验收见[计划编辑简报](schedule-editing/ai-task-brief.md#决策更新结构化定时触发器)。
