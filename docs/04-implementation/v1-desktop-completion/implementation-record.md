---
id: v1-desktop-completion-record
title: 首期桌面能力补齐实施记录
document_type: implementation-record
status: draft
authors:
  - name: GitHub Copilot
    role: agent
reviewers: []
created: 2026-12-20
updated: 2026-12-23
---

# 首期桌面能力补齐 · 实施记录

## 1. 状态与依据

四项能力已实现，本次新增的聚焦回归均通过。依据为[实施范围](scope.md)及其四份任务简报。变更保留在 `dev` 工作区，无数据库结构变更，未提交、推送或发布。

## 2. 已实现内容

| 子任务 | 实现与边界 |
| --- | --- |
| [任务成果](task-artifacts/ai-task-brief.md) | 从已有任务事件读取成果与文件改动摘要。应用内预览 Markdown、纯文本与 CSV，预览上限 128 KiB、表格上限 100 行。Electron 主进程用任务与成果 ID 向宿主重新校验打开路径，只允许白名单内的文档、媒体与归档文件。 |
| [MCP](mcp/ai-task-brief.md) | 锁定官方 SDK 2.4.1，支持 Stdio、Streamable HTTP 与旧版 SSE。测试连接时显示发现的工具名；内置和自定义智能体的交互调用需逐次批准，仅分析模式和无人值守计划不开放调用。 |
| [计划编辑](schedule-editing/ai-task-brief.md) | 复用新增表单和原保存接口，按原 ID 更新，保留启停状态、运行摘要与非预设频率；取消不写入。 |
| [桌面双语](localization/ai-task-brief.md) | 补齐四个一级页面的界面文字、提示和固定状态，切换时同步文档语言。保存值、用户内容、模型输出和后端消息保持不变。 |

## 3. 验证结果

以下均在 macOS arm64 于 2026-12-20 执行。

| 验证项 | 命令或方式 | 结果 |
| --- | --- | --- |
| Release 构建与 .NET 全量 | `dotnet build PeonyAI.slnx --configuration Release`；`dotnet test --project tests/PeonyAI.Tests/PeonyAI.Tests.csproj --configuration Release` | 构建 0 警告、0 错误；128 项测试通过。 |
| 成果 API | `TaskArtifacts_ReadsOnlyTheRequestedTaskHistoryAsync` | 覆盖任务隔离、空历史、Markdown、带引号 CSV、失效与越界路径、符号链接拒绝及读取上限。 |
| MCP | `McpClientTests` | 4 项通过，涵盖三种传输、协议失败、审批通过/拒绝/取消、SSE 连接关闭与 Stdio 进程退出。无需模型密钥。 |
| 桌面构建、lint、单元测试 | `npm --prefix src/app/desktop run build`；`npm --prefix src/app/desktop run lint -- --ignore-pattern 'resources/local-host/**'`；`npm --prefix src/app/desktop run test` | 构建、源码 lint 和 15 项 Vitest 通过。打包后 lint 排除生成的第三方宿主文件。 |
| 新增 Electron 流程 | `PEONYAI_TEST_REAL_OPEN=1 npm --prefix src/app/desktop run test:e2e -- --grep 'historical task reports\|editing a schedule'` | 2 项通过，覆盖历史成果、差异摘要、macOS 默认应用成功接收文件、编辑计划及新增/立即运行，四页双语与 1080 像素窄窗口浅深色。 |
| Electron 全量 | 先执行 `npm --prefix src/app/desktop run publish:host -- --rid osx-arm64`，再运行完整 Playwright 套件 | 5 项通过，1 项失败；打包宿主迁移启动用例通过。 |

## 4. 缺口与偏差

| 检查 | 实际状态 |
| --- | --- |
| 既有 Markdown 流式布局测试 | 期待在最后一个代码块出现 Mermaid 文本，实际内容仍为 `const pending = 1;`。未修改的 `dev` 基线有相同失败，本次未改动该用例。 |
| Windows、Linux、安装包实机与真实模型调用 | 未执行。MCP 用本地协议服务验证，不等同于实机跨平台或真实模型联调。 |

## 决策更新：自定义执行频率

桌面表单已移除四个固定预设，支持选择每天、周一至周五、每周或每月，并单独填写执行时间。周、月规则分别选择一周中的一天或每月日期。结果沿用现有 `cadence` 和时区，使用同一格式回填编辑。按全新数据处理，不增加旧频率兼容或迁移，不改后端。

- `npm --prefix src/app/desktop run test:e2e -- settings-workflows.spec.ts --grep 'editing a schedule'`：桌面构建和 1 个 Electron 用例通过。最终复跑验证了空时间不保存、自定义周与月规则、编辑回填、双语、1080×720 浅深色及无未处理页面异常。该用例模拟 API，不验证真实定时触发。
- `npm --prefix src/app/desktop run lint -- --ignore-pattern 'resources/local-host/**'` 和 `npm --prefix src/app/desktop run test` 均通过，Vitest 共 15 项。未跑完整 Electron 套件或跨平台实机。

## 决策更新：结构化定时触发器

结构化 `trigger` 取代上一阶段的字符串频率，支持一次、每天、每周多选、每月、分钟或小时间隔。宿主启动前错过的时间点不补跑，间隔从原起算时刻继续计算。手动执行、启停、执行历史保持原有行为。按全新数据库重新生成三个 Provider 的初始建库脚本，不迁移旧数据。

- Release 解决方案构建和 131 项 .NET 测试通过，覆盖到期匹配、时区与夏令时边界、间隔锚点、保存校验和 SQLite HTTP 往返。三个 Provider 均通过 EF `has-pending-model-changes`；未连接真实 PostgreSQL 或 SQL Server 实例。
- 桌面构建、源码 lint、15 项 Vitest 与聚焦 Electron 用例通过。Electron 验证了双语、每周多选、一次性、分钟／小时、夏令时无效起算时间及保存回填；该用例模拟 HTTP，不验证真实模型执行。全量 Electron 仍为 5 项通过、1 项已知 Markdown 流式布局失败。

## 决策更新：定时执行回看

- 到点执行和立即运行共享 `TaskExecutionCoordinator`，保留用户提示、回复、步骤和成果事件。执行记录新增可空任务 ID，继续保存摘要；任务创建前失败时仅有失败摘要。「运行中」通过 `GET /api/schedules/runs/active` 读取当前宿主的活动执行，结束后从列表移除。未改动触发判断、错过不补跑和无人值守 MCP 限制。
- `dotnet test` 针对 `WebApiIntegrationTests`、`EntityFrameworkRepositoryTests`、`ExtensionsAndSchedulingTests`、`PeonyMafAndModelsTests` 共 112 项通过。新增行为验证使用受控 Agent 和真实 SQLite，覆盖立即运行、到点执行、失败和取消，独立仓储实例可回读历史及事件。
- `dotnet build PeonyAI.slnx --configuration Release --no-restore` 通过。三个 Provider 通过 EF `has-pending-model-changes`，重新生成的 `InitialWorkspace` 仅用于新库。未连接真实 PostgreSQL 或 SQL Server，未操作现有开发数据库。
- 桌面构建、源码 lint、网络层 15 项 Vitest 通过。`settings-workflows.spec.ts` 两项 Electron 用例通过；其中回看用例用模拟 HTTP 验证活动切换、重新加载后跳转、完整回复、成果预览，以及中英和最小窗口的浅深色状态。未重跑完整 Electron 套件，未做真实模型或跨平台实机验收。

## 决策更新：macOS arm64 安装包验收（2026-12-21）

- Markdown 流式输出期间显示代码和 Mermaid 源文，完成后再高亮和绘图。打包窗口改用 `peonyai://desktop`；仅绑定随机回环端口且配置令牌的内嵌宿主放行该来源，不放行 `null` 或任意网页。空凭据配置启动时不访问钥匙串，实际密钥仍用系统加密存储。
- API 和桌面构建、源码 lint、18 项 Vitest、8 项 Electron 用例通过。嵌入式回归验证专用来源可访问、无令牌返回 401、未知来源不放行，以及空配置无需安全存储即可启动。
- 从本机未签名 DMG 复制并启动应用。通过本地模拟模型执行任务，确认审批前文件未变、审批后实际写入、成果可预览、恢复后文件字节与原文件一致。另用已登录的 Codex 在「仅分析建议」模式下收到真实流式回复，临时工作区未改变。两条流程均确认退出后内嵌宿主停止。
- 同一 DMG 直连本机 llama.cpp（`b13559`）运行的 Qwen2.5-0.5B-Instruct（`Q4_K_M`）。通过「测试连接」、模型绑定、Peony Agent 流式回复及任务完成检查；界面正文与流式事件一致，临时工作区未改变，退出后宿主停止。模型在 Agent 上下文中未按短提示返回指定词，本项只验证集成链路，不代表模型回答质量达标。
- Windows、Linux、macOS Intel、签名与公证和云端模型提供方尚未验收；产物未发布。

## 决策更新：桌面任务分页（2026-12-21）

- 主页侧栏通过现有宿主分页接口每次读取 20 条任务；当前任务按 ID 独立于页码读取，翻页不改变对话或中断事件订阅。新建任务成功后回到第一页并打开新对话。
- 定时执行记录按 ID 打开任务，即使任务未出现在当前页；返回 404 时保留原提示并留在执行记录。桌面不再请求全量任务列表，不改后端、数据库、鉴权或事件协议，不回退到不支持分页的旧宿主。
- macOS arm64 上 `npm --prefix src/app/desktop run test:e2e`（关闭可选的真实云服务模式）完成桌面构建，9 项 Electron 用例通过。新增分页用例使用模拟 HTTP 响应，验证首尾页、详情延迟时保留会话、新建回第一页、双语和最小窗口缩放；定时回看用例验证页外任务、404、完整会话和成果预览。
- `npm --prefix src/app/desktop run lint -- --ignore-pattern 'resources/local-host/**'`、`npm --prefix src/app/desktop run test` 和 `git diff --check` 通过，Vitest 共 18 项。未重打安装包，未重新验收跨平台或真实模型，现有演示未替换。

## 决策更新：主页回复操作（2026-12-22）

- 内置 Peony Agent 和自定义 Agent 可为最新一轮生成独立文本备选。原问题、原回复和原运行时会话均保留，不重读附件或调用工具。拒绝旧轮次、运行冲突及外部 Agent 的生成请求；宿主异常退出后，事件订阅会结束未完成的备选生成。
- 原回复、备选回复和外部 Agent 的已完成文本回复均可独立点赞、点踩或清除。反馈随本机任务事件保存，不上传、不改任务状态，无需数据库迁移。桌面从最后收到的序号继续订阅。
- macOS arm64 上 Release 方案构建、153 项 MSTest、桌面构建与 lint、18 项 Vitest、10 项 Electron 用例通过。真实 HTTP 与临时 SQLite 使用受控模型验证无工具与附件、取消、拒绝并发、中断恢复和反馈保存；Electron 使用模拟宿主验证重连、刷新、复制、失败后保留反馈、键盘、中英文和最小窗口的浅深色样式。
- 本次未使用真实云端模型，未重打安装包，未验收 Windows、Linux 或 macOS Intel。

## 决策更新：无文件夹对话（2026-12-22）

- 主页新对话默认不绑定目录，Peony Agent 和应用内自定义 Agent 可直接聊天。复用任务状态、SSE、取消、重新生成和赞踩；追问不引入备选回复、反馈或本机工具。工作区需显式选择，既有任务绑定不变。外部 Agent 和定时任务继续使用原目录规则。
- 任务的目录外键改为可空，保留非空外键及级联行为。SQLite 用 EF 和临时文件实测；PostgreSQL 18.4、SQL Server 2025 在隔离容器执行 EF 生成脚本。三个 Provider 均验证了保留旧任务与事件、空目录写入、拒绝错误外键、级联删除、无损降级，以及存在普通对话时拒绝降级。未操作现有开发和安装版数据。
- macOS arm64 上 Release 构建、160 项 MSTest、桌面源码 lint、18 项 Vitest、11 项 Electron 测试通过。HTTP 使用真实宿主、临时 SQLite 和受控模型验证请求内容与运行结果；新增 Electron 测试使用模拟宿主验证零目录、重开与追问、禁用文件入口、外部 Agent 和显式目录。未重打安装包或使用云端模型，未做跨平台实机验收。

## 决策更新：应用 Logo 与新建任务动画（2026-12-23）

- Owner 回复「这个范围实施」后，按 [Logo 接入简报](logo-integration/ai-task-brief.md)替换应用 SVG、通用 PNG 与 macOS PNG。保留现有引用、1024px 平台资源和 macOS 白色圆角容器；应用运行时不读取原型。原型基线已提交为 `24ce09c`，应用接入随后按用户要求提交为 `f09215a`，未推送或发布。
- 十套精选 SVG 在构建时内联导入，保持直立 P 字形、原效果和三秒时长。初次随机选择，每轮等待浏览器动画实际结束，再从其余九套随机选择，不连续重复。输入与主页数据刷新不重启；离开空态移除动画，返回重新选择。系统减少动态效果显示静态 P，偏好变化即时生效，不新增设置、文案或依赖库。
- 真实 Electron 首次检查发现首轮未切换。通过隔离内联 SVG 的父级重渲染、避免效果清理提前取消动画修复；同一检查复跑通过。使用取消标记忽略旧完成回调，DOM 移除负责取消原生动画。
- macOS arm64 上桌面构建、29 项 Vitest 与两项 `desktop-layout.spec.ts` 用例通过。Logo 的 11 项 Vitest 覆盖十种初选、统一路径和有限播放资源；Electron 使用模拟 HTTP，验证首套自然播放结束后切换、所有资源的 3000ms 单次时长、受控候选选择、输入前后动画起点一致、静态回退与恢复、进入任务后无残留动画、返回空态及 96px 尺寸。浅深色截图检查已完成，最小窗口在 125% 缩放下做行为检查，正常缩放下截图。
- `npm --prefix src/app/desktop run lint -- --ignore-pattern 'resources/local-host/**'` 与源码诊断通过。未排除生成目录的 lint 在既有第三方宿主文件报错，未修改这些文件。两份新 PNG 的 1024px 尺寸已检查，macOS 图标已目视核对；未重打安装包、验收安装后图标或 Windows/Linux 实机，未重跑完整 Electron 套件与后端测试。

## 决策更新：公共 Loading 控件（2026-12-23）

- Owner 回复「按这个范围实施」后，按[Loading 简报](loading/ai-task-brief.md)完成共享 `Loading` 和 `AnimatedLogo`。十套 SVG 移到共享控件目录，更新生成脚本；不保留重复副本，不改品牌静态资源、依赖、请求和后端。
- Loading 每次挂载随机选择一套，以原三秒周期重复同一套；输入、主题和语言变化不重新抽取或替换状态节点。支持 32 / 64 / 96px、两种布局、必填加载标签及隐藏可见文字；使用单一 `role="status"`，每实例隔离 SVG ID 和引用。系统减少动态效果时显示静态 P，恢复后仍使用本实例已选动画。
- 首批接入任务列表、成果列表、成果预览和定时执行记录的实际加载分支。成功、失败、空列表、取消或离开页面时按原状态移除，不为播完动画多等三秒；已有数据后台刷新保留原内容。新建任务页仍为装饰性 Logo，每轮结束选择另一套动画。
- macOS arm64 上三份聚焦 Vitest 共 25 项通过，桌面构建、排除既有生成宿主目录的源码 lint 和源码诊断通过。`npx playwright test tests/desktop-layout.spec.ts --workers=1` 三项真实 Electron 用例通过，覆盖十套初选和固定重播、自然周期、实例引用隔离、四处接入、成功与失败、后台刷新、卸载清理、欢迎页轮换和原布局回归。测试使用独立数据目录和模拟宿主，不调用真实模型。
- 验证中保留应用原有 15 秒查询缓存；成果刷新测试仅推进测试时钟使缓存过期，并等待真实请求后检查，不修改产品缓存策略。旧欢迎页测试的通用动画定位因同时存在 Loading 而匹配两项，现限定到欢迎页。浅深色截图固定到 1.5 秒可见帧，已目视核对 Logo、加载文字和布局；最小窗口及 125% 缩放行为检查通过。
- 未提交、推送或重打安装包；未重跑完整 Electron 套件、后端或真实模型测试，未验收 Windows、Linux、macOS Intel 和安装后图标。开发应用与宿主仍在运行。文档 `status` 和 `reviewers` 保持原值，不代替人工确认。

## 决策更新：会话中切换工作目录（2026-12-23）

- 按[会话目录切换简报](conversation-workspace/ai-task-brief.md)实施。Peony Agent 和应用内自定义 Agent 可在同一会话反复选择、切换或清除目录，重开后保留选择。切换只影响下一条消息，正在执行的操作与既有文件归属不变。外部 Agent 与定时任务继续使用原目录规则。
- 复用任务事件保存选择与文件变更归属，历史记录回退到创建时的目录。不迁移数据库或移动文件。发送携带期望目录，过期请求不启动；桌面刷新选择、清除过期附件并保留待发正文。需求、架构及详细设计已同步，评审字段保持原值。
- macOS arm64 上解决方案构建、167 项 MSTest、桌面构建、排除生成宿主目录的源码 lint、42 项 Vitest、3 项 Composer Electron 用例均通过。真实宿主使用临时 SQLite 和受控模型验证两类内置 Agent 的连续对话、运行中修改下轮目录、过期请求与历史文件预览和恢复；Electron 使用模拟宿主验证重开后保留选择、失败与重试、外部 Agent 仍要求目录。
- 未调用真实云端模型，未重打安装包，未进行 PostgreSQL、SQL Server 或其他桌面平台的本次实机验收。

## 决策更新：外部 Agent 切换工作目录（2026-12-23）

- 按 Owner 在[会话目录切换简报](conversation-workspace/ai-task-brief.md)中确认的方案，Codex、Claude Code、GitHub Copilot、Pi Agent 和 Google Antigravity 接入同一套目录切换流程，可在同一对话中从一个已选目录切换到另一个。新目录从下一条消息起生效，不改变正在执行的操作和旧文件归属。
- 只有目录一致且适配器支持原生续接时，宿主才传入旧会话标识。需要新开原生会话时，继续使用同一个 Agent，仅传入之前的用户文字和原始回复，不传旧附件、审批决定或工具状态，并在聊天中提示。ACP 对可切换目录的对话只发送单次审批选项，不把确认升级为永久授权。定时执行不变。
- macOS arm64 上解决方案构建、168 项后端测试、桌面构建、排除生成宿主目录的源码 lint、42 项 Vitest、3 项 Composer Electron 用例通过。随后补充的 ACP 审批与旧任务兼容聚焦用例也通过。目录续接使用临时 SQLite 和受控适配器验证，桌面使用模拟 Codex 宿主；未调用真实外部模型，未验收其他平台或重打安装包。
- 外部 Agent 暂不能无目录开聊或清除目录继续聊。本机 Codex 与 Antigravity 尚未验证能关闭全部本地工具并阻止访问用户文件；未以默认目录或只读沙箱代替无目录模式。文档评审字段保持原值。

## 决策更新：对话列表管理（2026-12-24）

- 按[对话列表管理简报](conversation-management/ai-task-brief.md)接入侧栏行菜单。置顶顺序保存在任务记录中，最后置顶的优先，全局排序后再分页；取消置顶回到最近活动顺序，重命名不刷新活动时间。手工标题修剪后限 120 个 UTF-16 代码单元，不修改标题列或存量标题。
- 删除需确认。排队、运行、等待审批或重新生成中的任务不可删除；成功时移除本地对话及关联记录并结束其事件流，不访问工作目录或外部运行时，不清理备份或定时执行历史。删除当前对话后回到新建对话。
- macOS arm64 上解决方案构建、171 项后端测试、桌面构建、源码 lint、42 项 Vitest 及 `desktop-layout.spec.ts` 的 3 项 Electron 用例通过。真实 API 使用临时 SQLite，验证置顶排序、迁移与数据保留、正在运行时拒绝删除、删除后关闭事件流和保留磁盘文件；Electron 使用模拟宿主验证跨页置顶、改名、取消置顶、删除确认、失败和成功。
- 三个 Provider 的模型快照检查均通过。独立 PostgreSQL 18 容器验证了 EF 迁移升级、存量记录默认不置顶、跨页顺序和回退保留会话。SQL Server 仅检查模型及生成的迁移脚本，未在实例上执行；未使用用户数据库、真实模型或重打安装包。人工评审字段保持原值。

## 决策更新：对话执行展示（2026-12-24）

- 按[对话执行展示简报](conversation-run-presentation/ai-task-brief.md)复用 Peony AI Loading、任务状态和现有事件流。待办清除只隐藏当前对话的当前快照；同一步工具更新归并为一行，成功后默认折叠。Codex、GitHub Copilot 和采用 ACP 的适配器使用已有的工具状态事件，未开放新的执行权限。
- 内置 Peony 执行器在工作区支持待办全量快照，并从模型响应读取模型与 Token；重复用量不重复计数，缺失调用用量时不估算。完成时间和耗时由宿主记录，原始和备选回复分别展示；失败或取消不展示成功摘要。新增字段继续使用现有事件存储，无须数据库迁移。
- macOS arm64 上解决方案构建、176 项后端测试、桌面构建、源码 lint、42 项 Vitest 和 6 项 Electron 回归通过。模型和外部事件使用受控响应或回放，API 使用临时 SQLite，Electron 使用模拟宿主；未调用付费模型或实测外部运行时，未重打安装包。人工评审字段保持原值。
- 本地验收反馈后，将 Loading 从输入区移到当前回复末尾，复制等操作在各自的原始或备选回复结束后显示。工具状态统一靠右，只有可展开的工具行显示展开指示。待办仍在输入框上方，审批规则不变。
