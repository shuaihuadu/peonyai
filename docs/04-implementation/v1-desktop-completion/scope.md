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
updated: 2026-12-23
---

# 首期桌面能力补齐 · 实施范围

## 决策更新：公共 Loading 控件

2026-12-23，Owner 回复「按这个范围实施」后，已按[Loading 简报](loading/ai-task-brief.md)完成公共控件及四处接入。Logo 集成已提交为 `f09215a`，未推送；Loading 改动未提交，实际验证见[实施记录](implementation-record.md#决策更新公共-loading-控件2026-12-23)。

| 可复用能力 | 实施前 | 实施方式 |
| --- | --- | --- |
| [LogoAnimation](../../../src/app/desktop/src/views/logo-animation.tsx)和应用自有十套 SVG | 新建任务空态随机初选，每轮结束换一套；支持系统减少动态效果 | 提取共享动画展示与资源，保留主页轮换；Loading 每次出现随机选一套，在本次等待期间重复同一套 |
| [主页](../../../src/app/desktop/src/views/home-view.tsx) | 任务列表、成果列表和成果预览分别显示双语加载文字 | 只在初次无数据的加载分支接入公共控件，错误、空态及已有内容的后台刷新保持原行为 |
| [定时任务页](../../../src/app/desktop/src/views/schedules-view.tsx) | 执行记录初次加载显示状态文字 | 使用同一控件及现有执行记录加载文案，不改变运行状态和请求 |
| [主题](../../../src/app/desktop/src/styles/app.css)与[双语资源](../../../src/app/desktop/src/shared/i18n/resources.ts) | 已有主题色和各场景加载文案 | 复用主题 token 和调用方文案，不增加依赖、全局状态或重复翻译 |

- 公共 `Loading` 提供 `size`（32 / 64 / 96px）、`layout`（横排 / 居中）和必填 `label`；默认 64px 居中，可隐藏可见文字但保留辅助技术标签。控件由调用方按实际加载状态挂载和移除，不直接发起请求。
- 每次挂载等概率随机选择十套之一；同次加载只重复所选动画，重渲染、输入、主题及文案切换不重新抽取。不同加载允许重复，不保证跨实例或跨次不重复。真实请求完成、失败或取消后立即移除，不等待三秒动画结束，不显示模拟进度。
- 新建任务页仍为 96px 装饰性 Logo，每轮结束随机换成不同动画；不把欢迎空态变成加载状态。共享动画采用每实例唯一的 SVG 标识及引用，避免同一动画同时显示时的遮罩和路径冲突。
- 系统减少动态效果时显示静态 P；Loading 仍以 `role="status"` 和双语标签表达正在加载。SVG 不重复朗读，动画重播不反复发布状态，固定尺寸避免布局抖动。
- 首批仅接入上述四处加载状态。暂不替换按钮内连接测试转圈、Markdown 组件内部加载、流式回复指示、全局启动/断连提示；不增加全屏遮罩、最短展示时长、全局 Loading 管理器或设置项。
- Owner 已确认复用十套 Logo 动画、同次等待重复同一套、三个尺寸及四处首批接入；不扩大到其他等待状态。文档的 `status` 和 `reviewers` 仍由人工确认。

## 决策更新：应用 Logo 与新建任务动画

原型已在 `24ce09c` 提交，Owner 于 2026-12-23 回复「这个范围实施」。应用接入已完成，沿用已选定的直立 P 字形和十套三秒动画，具体文件边界与验收见 [Logo 接入简报](logo-integration/ai-task-brief.md)和[实施记录](implementation-record.md)。

| 复用位置 | 当前行为 | 本次调整 |
| --- | --- | --- |
| 桌面端 `public/logo.svg` 与两份 PNG | 导航、内置 Agent、页面图标、Electron 和打包配置共用旧牡丹资源 | 原路径替换为新 P，保留平台图标规格与现有引用 |
| `HomeView` 的新建任务空态 | 96px 图片通过 `logo.svg?bloom#petals` 播放旧花瓣动画 | 在同一位置随机播放十套动画，每套完整结束后随机换成不同的一套 |
| 原型中的精选 SVG | 已验证十套动画、三秒周期及减少动态效果回退 | 迁入应用自有资源，保留字形与动画，不在产品运行时引用原型目录 |

- 初次进入随机选择；连续两轮不重复，不要求每十轮恰好遍历全部。进入任务后停止，返回新建任务页重新选择。
- 开启系统减少动态效果时只显示静态 P，不轮播；不新增用户设置或界面文案。
- 不改变任务创建、消息、侧栏布局、数据、权限、后端、官网或发布配置。此次不推送、不创建 PR；应用接入后的提交不包含在本轮原型提交中。
- 以实际播放结束驱动切换，并验证卸载清理、偏好变化、十套资源与浅深色展示；平台安装包实机验收与桌面端构建结果分开记录。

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

## 决策更新：回复操作

Owner 已确认先补齐主页回复工具栏中的重新生成、点赞和点踩。文件范围与验收见[回复操作简报](response-actions/ai-task-brief.md)。

| 可复用能力 | 实施前 | 本次改动 |
| --- | --- | --- |
| [主页回复工具栏](../../../src/app/desktop/src/views/home-view.tsx#L246) | 按用户消息和流式事件生成会话视图，复制已实现，另外三个按钮禁用 | 保留工具栏，在同一问题下显示原回复和备选回复；按回复管理互斥反馈和加载状态 |
| [任务服务](../../../src/core/PeonyAI/Services/TaskService.cs#L70)与[执行协调器](../../../src/core/PeonyAI/Tasks/TaskExecutionCoordinator.cs#L47) | 普通追问会续用会话；启动执行会取消同任务的旧执行，且写入新的用户消息 | 添加独立的重新生成入口，复用任务归属校验、执行取消和 SSE 发布；同任务有执行时拒绝重新生成，不取消或替换其他执行 |
| [内置智能体](../../../src/core/PeonyAI/Agents/PeonyAgentAdapter.cs#L49) | 内置和自定义 Agent 共用模型选择及流式执行；常规执行会装配工具 | 复用已配置的模型和智能体指令，单独生成文本，不启动工具、外部进程或原运行时会话 |
| [本地任务事件](../../../src/core/PeonyAI.Abstractions/Core/Tasks/ITaskEventStore.cs) | 事件已按序持久化并能通过原 SSE 重放 | 用事件序号标识问题和回复；生成尝试及反馈随任务事件保存，不加表、不迁移旧数据、不上传反馈 |

- **重新生成**：首期只开放给 Peony Agent 和应用内自定义 Agent 的最新一轮已完成文本回复。只提交当前任务 ID 和目标回复序号，由宿主找到原问题和它之前的会话正文。显示独立的备选回复，不重复添加用户消息，不覆盖原回复，不改变后续普通追问的会话状态。生成失败或取消保留原回复，并允许重新尝试。
- **不会重跑操作**：不调用文件、命令、Skills、MCP 或其他工具，不复用原批准，不重新读取附件，也不向模型提交工具调用记录。界面在重新生成入口说明这是文本备选，不是重新执行任务。外部 Agent 的重新生成不纳入本轮，避免假设各运行时都能从指定消息重开会话并禁止工具。
- **点赞和点踩**：适用于能从任务历史定位的已完成文本回复，包括外部 Agent 和生成的备选回复。按回复独立保存，同一回复最多一种反馈；再次点击当前项清除，点击另一项切换。只写本地宿主，重启后回显，不改任务状态或更新时间，不发送给模型。
- **首个验收**：受控模型执行一次重新生成；同一问题仍只有一条用户消息，原回复不变，备选回复有独立事件序号，模型请求不包含工具。再用同一任务验证赞、踩、取消和事件回放。原生连接器、三档协作模式调整和发布验收不在本任务内。

## 拟议决策：无文件夹对话

已按确认的「新对话默认不绑定文件夹」方向实施。首版只支持 Peony Agent 和应用内自定义 Agent；既有工作区任务继续使用原目录、权限、审批与恢复。代码边界见[无文件夹对话简报](folderless-chat/ai-task-brief.md)，实际验证见[实施记录](implementation-record.md#决策更新无文件夹对话2026-12-22)。

| 可复用能力 | 实施前 | 实施方式 |
| --- | --- | --- |
| [任务服务](../../../src/core/PeonyAI/Services/TaskService.cs)与[任务仓储契约](../../../src/core/PeonyAI.Abstractions/Core/Tasks/ITaskRepository.cs) | 创建和继续执行都查找文件夹；任务必须保存文件夹 ID | 任务的文件夹引用可空，服务按有无文件夹分流；保留既有任务 ID、事件、顺序及绑定任务的删除行为 |
| [Peony Agent 文本流](../../../src/core/PeonyAI/Agents/PeonyAgentAdapter.cs) | 重新生成已能用相同模型配置发起无工具的独立文本流 | 复用模型解析、指令和文本流处理；普通对话从任务事件恢复原始对话，不把备选和反馈混入模型上下文 |
| [任务 API](../../../src/webapi/PeonyAI.Api/Controllers/TasksController.cs)和[桌面主页](../../../src/app/desktop/src/views/home-view.tsx) | 已有创建、追问、取消和回复操作；新任务会自动采用已有文件夹 | 保留接口路径和回复工具栏，创建时区分未选目录与显式选目录；不自动借用默认或上次目录 |

- **首版限制**：不接入外部 Agent 的无文件夹运行，不补默认空项目，不改变定时任务和 Electron 安全配置。首版不支持会话内更换目录，后续变更见下一节。选外部 Agent 时，仍须选文件夹再发起任务。
- **首个验收**：没有任何文件夹的临时数据库也能创建普通对话；模型请求没有目录、附件或工具。显式提供不存在的 ID 仍按现有契约拒绝。已有工作区不需要重新绑定。

## 拟议决策：会话中切换工作目录

已按「开始实现吧」实施内置 Agent 的会话目录切换。新建和追问均可不选目录；同一个会话可从无目录选到 A、从 A 换到 B，也可切回无目录。不重建会话，不自动选择默认目录。详见[会话目录切换简报](conversation-workspace/ai-task-brief.md)。

| 可复用能力 | 现状 | 拟实施方式 |
| --- | --- | --- |
| [任务服务](../../../src/core/PeonyAI/Services/TaskService.cs)与[执行协调器](../../../src/core/PeonyAI/Tasks/TaskExecutionCoordinator.cs) | 追问根据任务目录选择纯文本或工作区执行 | 继续复用两条执行路径，改由每轮启动时确认的目录决定；保留同一任务的对话历史 |
| [任务仓储](../../../src/core/PeonyAI.Abstractions/Core/Tasks/ITaskRepository.cs)与[任务事件](../../../src/core/PeonyAI.Abstractions/Core/Tasks/ITaskEventStore.cs) | 按任务保存目录和事件；成果读取和变更恢复依赖任务目录 | 分开记录当前选择和每轮目录；历史文件相关操作仍按原目录解析，旧记录继续使用原绑定 |
| [任务 API](../../../src/webapi/PeonyAI.Api/Controllers/TasksController.cs)与[桌面主页](../../../src/app/desktop/src/views/home-view.tsx) | 目录选择只对草稿开放 | 复用现有目录菜单和网络层；在同一会话中显式选择、切换或清除目录，并在重开会话后保留选择 |

- **生效时机**：允许在回复中选择下一轮目录，不更改、不取消当前执行；目录变更后不沿用草稿中上一目录的附件，也不跨目录沿用批准。切回无目录后，新消息使用纯文本路径，不借用旧目录或默认目录。
- **实施范围**：Peony Agent 和应用内自定义 Agent。外部 Agent 保持原目录，各适配器的无目录运行与跨目录续接后续单独评估，不自动换用 Peony Agent。定时执行规则不变。
- **首个验收**：同一任务从无目录切至 A、B 并切回无目录，历史连续，最后一轮没有工作区工具。用 A、B 下不同内容的同名文件验证历史预览和恢复不会指向新目录。

### 后续范围：统一所有 Agent 的目录行为

Owner 明确要求所有 Agent 的目录行为一致，不接受 Codex 等外部 Agent 仍强制选择并锁定目录。范围包括 Peony Agent、应用内自定义 Agent、Codex、Claude Code、GitHub Copilot、Pi Agent 和 Google Antigravity。沿用本节的下一条消息生效、当轮目录固定、历史文件归属不变，以及选择在重开后保留的规则。当前外部 Agent 的限制是待解决差距，不是目标行为。

| 可复用能力 | 扩展方式 |
| --- | --- |
| [任务服务](../../../src/core/PeonyAI/Services/TaskService.cs)、[执行协调器](../../../src/core/PeonyAI/Tasks/TaskExecutionCoordinator.cs)与[任务事件](../../../src/core/PeonyAI.Abstractions/Core/Tasks/ITaskEventStore.cs) | 复用选择、并发校验、当轮目录和历史文件归属；目录能力与 Agent 类型、重新生成能力分开判断。 |
| [统一执行请求](../../../src/core/PeonyAI.Abstractions/Core/Agents/AgentRunRequest.cs)和各外部适配器 | 区分无目录文本轮与有目录执行轮；逐个验证运行时的无工具模式、目录限制和原生会话续接。适配器继续独立，不引入互相引用。 |
| [任务 API](../../../src/webapi/PeonyAI.Api/Controllers/TasksController.cs)和[桌面主页](../../../src/app/desktop/src/views/home-view.tsx) | 复用现有目录接口、选择菜单、附件清理和错误提示，不新开对话、不自动换 Agent。 |

- **已确认的接续方案**：优先使用运行时支持的安全原生续接；不能原样续接时，在同一 Peony AI 对话内用原始文本历史启动所选 Agent 的新原生会话，并明确提示哪些原生状态未保留。不把旧目录的附件、权限或工具状态带到新目录。已有目录之间的切换已接入共享宿主；无目录未放行。
- **完成门槛**：五个外部适配器逐个验证无目录、A、B、清除，且无目录时不能访问用户文件或执行命令。不能仅靠隐藏界面入口、改工作目录、只读权限或提示词达到这条要求；未证实隔离能力时记录具体阻塞，不宣称统一完成。验收与变更边界见[会话目录切换简报](conversation-workspace/ai-task-brief.md)。

## 决策更新：对话列表管理

Owner 回复「开始实施」后，按确认范围在侧栏对话行的「⋯」菜单提供删除、重命名、置顶和取消置顶，最后置顶的对话在最前。只管理 Peony AI 的会话记录，不调用外部 Agent 删除原生会话。

| 可复用能力 | 原有行为 | 实施方式 |
| --- | --- | --- |
| [任务仓储](../../../src/providers/persistence/PeonyAI.Persistence.EntityFrameworkCore/Repositories/TaskRepository.cs)及[任务契约](../../../src/core/PeonyAI.Abstractions/Core/Tasks/ITaskRepository.cs) | 已保存会话标题，分页按最近活动排序；任务事件、审批和文件变更记录关联任务 | 重用标题列和现有删除约束，增加置顶顺序，先全局排序再分页；存量对话默认不置顶 |
| [任务服务](../../../src/core/PeonyAI/Services/TaskService.cs)与[任务 API](../../../src/webapi/PeonyAI.Api/Controllers/TasksController.cs) | 支持按 ID 读取、继续聊天和取消运行 | 新增标题、置顶状态和删除操作；管理操作不启动 Agent，删除与同一任务的执行、恢复操作互斥 |
| [桌面主页](../../../src/app/desktop/src/views/home-view.tsx)与[宿主客户端](../../../src/app/desktop/src/shared/network/host-client.ts) | 已分页加载列表并按 ID 读取选中会话 | 复用查询缓存、主题和双语文案，增加可用键盘操作的行菜单、重命名输入和删除确认 |

- 置顶始终排在未置顶之前；再次置顶排到最前。新消息、重命名不改变置顶顺序；取消置顶后按现有活动时间排序。置顶和标题在重启后保留。
- 只允许删除已停止的对话。确认后删除本地对话及关联记录，不删除或恢复工作目录文件、不清理备份文件、不删除定时计划及其执行记录。删除后不再从该对话访问成果预览和文件恢复；定时执行记录仍在，已删除的对话不能打开。不加回收站和批量管理。
- 实现边界见[对话列表管理简报](conversation-management/ai-task-brief.md)，验证结果见[实施记录](implementation-record.md)。

## 拟议决策：对话执行体验

参考 VS Code Copilot 的信息位置，不复制其外观。保留现有输入区的停止按钮，将运行提示、待办、工具详情和完成摘要放在同一对话中。

| 可复用能力 | 现状 | 拟实施方式 |
| --- | --- | --- |
| [公共 Loading](../../../src/app/desktop/src/components/ui/loading.tsx)和[桌面主页](../../../src/app/desktop/src/views/home-view.tsx) | 已有品牌动画、运行状态、停止和减少动态效果支持 | 输入区上方固定显示小型 Logo Loading；有文本或工具输出时仍显示，结束后移除，等待审批时明确显示等待状态 |
| [共享 ACP 适配器](../../../src/core/PeonyAI.AgentClientProtocol/AcpAgentAdapter.cs)和[内置适配器](../../../src/core/PeonyAI/Agents/PeonyAgentAdapter.cs) | ACP 的 `plan` 已接收但压成单行文本；内置工具调用已有事件通道 | 将 ACP 原生计划转成结构化待办；内置和自定义 Agent 的工作区对话可通过仅更新待办的专用工具上报，不从回复推断 |
| [执行步骤事件](../../../src/core/PeonyAI.Abstractions/Core/Agents/AgentEvents/StepUpdatedEvent.cs)和[桌面对话投影](../../../src/app/desktop/src/views/task-conversation.ts) | 已有步骤标识、说明及折叠入口，工具完成和失败未统一区分 | 有可靠标识的工具更新按调用合并，显示图标与状态；成功项默认收起，失败和待审批项保持可见 |
| [执行协调器](../../../src/core/PeonyAI/Tasks/TaskExecutionCoordinator.cs)和[完成事件](../../../src/core/PeonyAI.Abstractions/Core/Agents/AgentEvents/RunCompletedEvent.cs) | 已保存每轮结束事件；内置已解析模型，尚未统一转发模型用量和耗时 | 同一完成事件增加可选字段，宿主记录完成时间与单轮耗时，适配器只提供有证据的模型和 Token 用量 |

- 待办在输入区上方可折叠或清除显示。清除只隐藏当前对话的当前清单版本，不停止运行、不发送指令、不删除历史；收到新清单可再次显示。没有结构化计划时不显示空面板。
- 完成摘要显示本地完成时间、该轮耗时、模型和 Token 用量。未上报的字段标为「未提供」，不估算，不跨轮累加；旧对话不回填。重新生成的摘要只属于对应备选回复。
- 首版支持所有 Agent 的运行提示与可核实的工具状态；待办先接内置工作区对话和共享 ACP 原生计划。非 ACP 外部运行时未提供统一计划或用量时不强行补齐。纯文本对话维持无工具约束，不新增数据库表、依赖、费用估算或工具权限。
- 首版范围及验收见[对话执行体验简报](conversation-run-presentation/ai-task-brief.md)，确认后开始业务编码。
