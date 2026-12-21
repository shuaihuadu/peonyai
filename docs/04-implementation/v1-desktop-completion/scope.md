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

## 决策更新：定时执行回看与桌面占位操作

Owner 于 2026-12-20 确认先按[定时任务回看简报](schedule-run-review/ai-task-brief.md)实施。回复操作与原生连接器仍待确认，不计入本次范围。

| 子任务 | 可复用的现有能力 | 目标行为 |
| --- | --- | --- |
| [定时任务回看](schedule-run-review/ai-task-brief.md) | `ScheduleExecutor` 统一处理到点执行和立即运行；`TaskExecutionCoordinator` 记录并发布完整任务事件；`TaskService` 和主页已支持回放、成果预览与文件恢复 | 定时执行复用可等待结束的任务执行路径，保留摘要，向执行记录关联任务 ID；「运行中」只列实际执行，执行记录可打开对应任务 |
| 回复操作 | 主页已按用户消息组织回复，`TaskService` 已支持继续对话，回复工具栏已提供统一控件 | 建议仅为当前任务最新一轮提供显式重新生成，保留原回复；赞、踩作为互斥的本地反馈，重启后保留，不上传 |
| 外部连接 | 已有 MCP 服务管理、工具发现和交互审批 | 未指定目标应用前保留 MCP 接入，不实现通用原生连接框架；原生连接由 Owner 先确认应用和首个操作 |

- 定时回看不另建回复或成果存储。创建任务之前就失败的执行保留错误摘要，不提供打开任务入口。「运行中」以宿主实际执行状态为准，不从计划启用标记或上次进程留下的任务状态推断。
- 定时执行保留既有触发规则、错过不补跑、不自动重试和无人值守权限边界；不向定时运行开放交互式 MCP 调用。沿用全新开发库策略，不迁移或自动删除旧库。
- 重新生成不是追加同一条提问的普通追问。是否允许再次执行会产生副作用的工具，需在实现前明确；不把已有批准直接当成本次重跑的授权。
- 首个验收：用可暂停的测试 Agent 分别触发到点执行和立即运行。执行期间显示在「运行中」，结束后从该列表移除；打开执行记录可查看完整回复与成果，重新打开应用后仍可回看，不重跑已结束或错过的执行。

## 拟议决策：桌面任务分页

待 Owner 确认。此项拟从原范围之外单独纳入，详细文件边界与验收见[桌面任务分页简报](task-pagination/ai-task-brief.md)。

| 可复用能力 | 现状 | 拟议改动 |
| --- | --- | --- |
| [任务分页和单任务 API](../../03-detailed-design/detailed-design.md#L353) | 后端已有 `GET /api/tasks/page` 与 `GET /api/tasks/{id}`，主页和定时记录跳转仍通过全量列表获取任务 | 在共享 `hostClient` 中接入这两个接口，不改后端契约、数据库或全量列表接口 |
| [主页任务侧栏](../../../src/app/desktop/src/views/home-view.tsx#L82) | 已有任务分组、选中 ID、查询刷新和事件订阅；当前任务从列表中查找 | 保留侧栏和任务流，按页读取；当前任务按 ID 独立于页码加载 |
| [定时记录跳转](../../../src/app/desktop/src/views/schedules-view.tsx#L122) | 已有按任务 ID 跳转和任务不存在提示 | 用单任务接口确认该任务，不要求它出现在当前页 |

建议固定每页 20 条，首页按更新时间展示，提供上一页和下一页。继续打开现有本地任务，不迁移数据，也不增加对旧版宿主 API 的兼容回退。回复操作、原生连接器、权限双维拆分和发布验收不并入本任务。
