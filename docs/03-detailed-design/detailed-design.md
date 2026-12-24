---
id: detailed-design-peonyai-desktop-agent
title: Peony AI · 详细设计
document_type: detailed-design
status: draft
authors:
  - name: GitHub Copilot
    role: agent
reviewers: []
created: 2026-12-05
updated: 2026-12-14
---

<!-- markdownlint-disable MD025 -->

# Peony AI · 详细设计

> 本文档细化 `PeonyAI.Abstractions` 契约、多模型 Provider 接入、内置 `Peony Agent`（MAF + 系统内置 Tools + 多路径 Skills + MCP）、外部 Agent 运行时适配器、定时调度器、SQLite 数据模型、本地 HTTP/SSE 接口、Electron 进程边界与桌面端 UI 规范。`status` 与 `reviewers` 由 Owner 人工确认，AI 不代签。

依据：[需求说明](../01-requirements/requirements.md)、[架构设计](../02-architecture/architecture.md)。专题方案见[智能体工作模式与权限模型](agent-modes-and-permissions.md)。

## 1. 核心抽象层设计（`PeonyAI.Abstractions`）

### 1.1 目录结构

```text
src/core/PeonyAI.Abstractions/
├── PeonyAI.Abstractions.csproj
├── Agents/
│   ├── IAgentAdapter.cs
│   ├── AgentDescriptor.cs
│   ├── AgentAvailability.cs
│   ├── AgentCapabilities.cs
│   ├── AgentRunRequest.cs
│   ├── AgentRunEvent.cs
│   ├── CustomAgentDefinition.cs
│   └── ExecutionMode.cs
├── Models/
│   ├── ModelApiFormat.cs           # 四种 API 格式
│   ├── ModelEndpointType.cs        # 自定义、OpenAI、Anthropic、Google、Azure
│   ├── ModelAuthenticationMethod.cs # 五种可选认证方式
│   └── ModelProviderConfig.cs
├── Tools/
│   ├── IBuiltInToolProvider.cs     # 系统内置 Tools 扩展契约
│   └── BuiltInToolDescriptor.cs
├── Approvals/
│   ├── IApprovalBroker.cs
│   ├── ApprovalRequest.cs
│   └── ApprovalDecision.cs
├── Folders/
│   ├── FolderInfo.cs
│   ├── ArtifactInfo.cs
│   └── FileChangeRecord.cs
└── Extensions/
    ├── SkillPathRecord.cs
    ├── SkillDescriptor.cs
    ├── McpServerDefinition.cs
    └── ScheduleDefinition.cs
```

### 1.2 核心接口与契约

#### `IAgentAdapter`

- `AgentDescriptor Descriptor { get; }`：返回 `Id`（`peony`、`codex`、`claude-code`、`github-copilot`、`pi-agent`、`antigravity`）、展示名、类型（`Builtin` / `External`）及能力标记（`SupportsStreaming`、`SupportsApproval`、`SupportsSessionResume`、`SupportsCustomInstructions`）。
- `Task<AgentAvailability> CheckAvailabilityAsync(CancellationToken cancellationToken = default)`：探测当前 Agent 运行时是否可用，返回 `IsAvailable`、检测到的版本号与安装提示。
- `IAsyncEnumerable<AgentRunEvent> RunAsync(AgentRunRequest request, CancellationToken cancellationToken = default)`：以统一流式事件执行任务，由宿主消费事件、持久化至 SQLite 并经 SSE 推送给前端。

#### `AgentRunRequest`

| 字段                | 类型                    | 说明                                                                              |
| ------------------- | ----------------------- | --------------------------------------------------------------------------------- |
| `TaskId`            | `Guid`                  | 当前任务 ID                                                                       |
| `FolderPath`        | `string`                | 已规范化的本机文件夹绝对路径                                                      |
| `Prompt`            | `string`                | 本轮用户输入                                                                      |
| `ExecutionMode`     | `ExecutionMode`         | `PlanOnly`（仅分析建议）/ `AskBeforeEdit`（修改前询问）/ `AutoHandle`（直接代办） |
| `ModelProviderId`   | `string?`               | 指定模型 Provider 配置 ID（内置 `Peony Agent` 及自定义 Agent 使用）               |
| `ModelId`           | `string?`               | 指定模型名称                                                                      |
| `ProfileContext`    | `string?`               | 本地用户信息摘要（称呼、角色、沟通偏好与背景）                                    |
| `ExternalSessionId` | `string?`               | 外部 Agent 运行时的会话 ID，用于多轮续跑                                          |
| `ContextFiles`      | `IReadOnlyList<string>` | 用户引用的文件相对路径                                                            |

`AgentRunRequest` 只描述单轮执行，不携带 `UserDefinedAgent` 等业务定义。创建任务、续聊与定时执行通过业务层 `AgentResolver` 统一选择运行时并解析模型默认值；自定义 Agent 由 `PeonyAgentFactory` 创建配置独立的 Peony 执行实例，名称、指令和技能清单不通过通用请求传递。显式指定的模型优先于定义中的默认模型。`TaskExecutionCoordinator` 只执行业务层传入的实例，不再根据智能体标识查询注册表。

#### `AgentRunEvent`（统一多态事件流）

| 事件类型           | 关键载荷                                                     | 用途                                 |
| ------------------ | ------------------------------------------------------------ | ------------------------------------ |
| `TextDelta`        | `Delta`                                                      | 助手正文流式增量                     |
| `StepUpdated`      | `StepId`、`Summary`、`Detail`、`Completed`、可选 `ToolStatus` | 按步骤 ID 更新同一条工具状态；兼容旧步骤 |
| `RunTodoUpdated`   | `Items`（每项包含 `Content`、`Status`）                        | 替换本轮待办快照；空列表清空            |
| `ApprovalRequired` | `ApprovalId`、`Title`、`Description`、`Preview`              | 暂停执行并弹出确认卡片               |
| `ArtifactProduced` | `ArtifactId`、`Label`、`Path`、`Kind`（markdown/table/file） | 更新右侧「成果预览」及对话内快捷卡片 |
| `FileChanged`      | `ChangeId`、`RelativePath`、`ChangeType`、`DiffLines`        | 更新右侧「文件改动」及一键恢复列表   |
| `SessionBound`     | `ExternalSessionId`                                          | 保存外部智能体多轮续跑 ID            |
| `RunCompleted`     | `Summary`、`Timestamp`、可选 `ModelId`、`TotalTokenCount`、`DurationMilliseconds` | 标记成功完成并保存摘要 |
| `RunFailed`        | `ErrorCode`、`Message`                                       | 标记执行失败并返回可读说明           |

`ToolStatus` 为 `pending`、`in_progress`、`completed` 或 `failed`；待办项的 `Status` 为前三种。Peony 执行器仅在工作区运行中开放 `update_run_todos`，最多接受 50 项、每项 500 个 UTF-16 代码单元；不改变文件权限或审批。ACP 可映射原生计划快照。工具状态来自运行时事件，不用正文推断，也不将原始工具入参、输出或 ACP 思考正文放入新的展示事件。

#### `IApprovalBroker`

- `Task<ApprovalDecision> RequestApprovalAsync(ApprovalRequest request, CancellationToken cancellationToken = default)`：通过 `TaskCompletionSource<ApprovalDecision>` 挂起当前工具或适配器执行。
- `bool SubmitDecision(Guid approvalId, ApprovalDecision decision)`：由 `POST /api/approvals/{approvalId}` 唤醒等待中的任务（`AllowOnce` / `AllowSession` / `Deny`）。

## 2. API 宿主与核心服务

### 2.1 模块划分

```text
src/core/PeonyAI/
├── Agents/
│   ├── PeonyMafAgentAdapter.cs     # 基于 Microsoft.Agents.AI 的 Peony Agent 与自定义 Agent 执行器
│   └── AgentRegistry.cs            # 汇总内置、自定义与外部 Agent 运行时适配器
├── Models/
│   ├── ChatClientFactory.cs        # 从 DI 策略按 ApiFormat 创建 IChatClient
│   ├── ModelConnectionResolver.cs  # 端点规则与独立认证组合
│   ├── IModelAuthenticationStrategy.cs # 显式认证策略契约
│   ├── IChatClientProvider.cs      # 核心内部使用的 SDK 适配契约
│   ├── OpenAIChatClientProvider.cs # Chat Completions
│   ├── OpenAIResponsesChatClientProvider.cs # Responses
│   ├── ClaudeMessagesChatClientProvider.cs # Anthropic Messages
│   └── GeminiGenerateContentChatClientProvider.cs # Gemini GenerateContent
├── Tools/
│   ├── BuiltInToolRegistry.cs      # 系统内置 Tools 注册与开关管理（保留扩展位）
│   ├── FileGuardService.cs         # 路径越界校验 + 修改前哈希备份 + 一键恢复原样
│   └── BuiltIn/                    # 内置工具实现（文件读写、办公文档、脚本执行、联网检索等，按需演进）
├── Extensions/
│   ├── SkillDirectoryScanner.cs    # 多路径本机 Skill 扫描（默认 ~/.peonyai/skills + 用户追加路径）
│   └── McpClientManager.cs         # ModelContextProtocol 客户端管理（Stdio / HTTP）与 AIFunction 桥接
├── Scheduling/
│   └── ScheduleRunnerService.cs    # BackgroundService 分钟级定时触发与执行记录落库
└── Services/                       # 任务、工作空间、模型与扩展等应用服务

src/webapi/PeonyAI.Api/
├── Program.cs                      # 配置、依赖注入、初始化与中间件
├── Controllers/                    # 按资源拆分的 MVC Controller Actions，承载 REST + SSE
├── Endpoints/Requests/              # HTTP 请求 DTO，保留现有命名空间
├── Models/
│   └── AnthropicMessagesBridge.cs   # HTTP 请求翻译与兼容 JSON/SSE 响应
└── Properties/launchSettings.json   # API 宿主开发启动配置
```

`PeonyAI` 使用标准 .NET SDK 构建核心类库，仅引用 `PeonyAI.Abstractions` 项目，不引用 ASP.NET Core、API 或外部运行时适配器。`PeonyAI.Api` 使用 Web SDK 构建可执行宿主，引用核心类库与外部适配器并负责依赖装配；`AnthropicMessagesBridge` 因直接读写 `HttpContext` 留在 API 层，复用核心模型服务。

跨核心服务与运行时适配器共享的业务 DTO、值对象和结果契约按业务模块放在 `PeonyAI.Abstractions`，不依赖 HTTP 或具体实现。仅用于 HTTP 绑定的请求 DTO（如 `AddSkillPathRequest`、`ToggleEnabledRequest`）保留在 API 项目，Controller 提取参数后调用核心服务，不因类型为 `public` 就上移到抽象层。

共享契约包括任务与事件记录、Agent 目录与可用状态、Agent 安装与更新结果、本机运行环境状态与安装结果、模型连接测试结果和通用操作结果；分别归入抽象层的 `Tasks`、`Agents`、`Extensions`、`Models` 与 `Operations` 目录。HTTP 专用健康检查响应 `HostHealth` 放在 API 的 `Endpoints/Responses`，其响应构造服务也由 API 持有；各运行时适配器专有的协议帧不作为全局共享 DTO 上移。

API 项目的 `Program.cs` 仅负责配置、依赖注入、宿主初始化、中间件和 `MapControllers()`。Controller 负责路由、请求校验、HTTP 状态与事件流输出；核心应用服务负责上下文组合、配置归一化及操作编排，直接注入 `PeonyAI.Abstractions` 中所需的领域仓储接口。公共 EF 项目实现并独立注册各仓储，API 在监听前直接调用 `DatabaseMigrator`；不保留组合接口或聚合转发类。审批、工具和协议兼容接口复用已有专门服务。

Electron 发布与启动 `PeonyAI.Api` 宿主（Windows 可执行文件为 `PeonyAI.Api.exe`）；核心 `PeonyAI.dll` 随宿主发布，不单独启动。HTTP 集成测试通过 API Controller 所在程序集定位入口，避免启动核心类库。现有类型命名空间、环境变量与数据目录保持不变。

保留现有 URL、成功响应的 JSON 字段与枚举契约，以及 201/202 的 `Location`。MVC 不自动改写空错误响应：绑定失败与必要请求体缺失仍返回空 400，非空请求体媒体类型错误仍返回 415，原无响应体的 404 继续为空，恢复接口继续允许空请求体。宿主令牌鉴权、SSE 序号与逐条刷新、Anthropic 兼容 JSON/SSE 均保持原协议。

自有 `/api` 非流式端点原先带正文的业务错误使用 RFC 9457 Problem Details（`application/problem+json`）。`code` 是稳定机器标识，`type` 为 `urn:peonyai:error:<code>`，`status` 与 HTTP 状态一致；`requestId` 和可用的 `traceId` 用于定位请求。核心服务以不依赖 HTTP 的 `ErrorDescriptor` 表达业务错误，API 决定状态码并在双语资源中查找 `title` 和 `detail`。未预期异常返回通用 `common.internal_error`（500），不在响应中回传异常类型、文字或堆栈。

错误文案默认 `zh-CN`；按 `Accept-Language` 权重匹配 `zh` / `en`（包括地区变体）到 `zh-CN` / `en-US`，并返回对应的 `Content-Language` 与 `Vary: Accept-Language`。桌面 JSON 请求发送当前界面语言，已有错误展示优先采用 `detail`，其次采用 `title`。语言选择仅影响错误文案，不改变请求数据的解析文化。

### 2.2 外部 Agent 运行时适配器规范与落地建议

各适配器项目仅依赖 `PeonyAI.Abstractions`，并通过静态扩展方法注册：

| 项目                    | 扩展方法                    | 是否有官方 .NET SDK           | 推荐协议与落地方式                                                                                               |
| ----------------------- | --------------------------- | ----------------------------- | ---------------------------------------------------------------------------------------------------------------- |
| `PeonyAI.GithubCopilot` | `AddPeonyAIGithubCopilot()` | 有（`Microsoft.Copilot.SDK`） | 集成官方 `Microsoft.Copilot.SDK`，显式通过 stdio 子进程启动 SDK 配套运行时，保留进程隔离、流式事件与工具审批     |
| `PeonyAI.Codex`         | `AddPeonyAICodex()`         | 无（仅 TS SDK）               | 进程外子进程对接 `codex app-server`（JSON-RPC 2.0 over stdio，双向流式与审批），简单场景回退 `codex exec --json` |
| `PeonyAI.ClaudeCode`    | `AddPeonyAIClaudeCode()`    | 无（仅 TS / Python SDK）      | 进程外子进程对接 `claude -p --verbose --output-format stream-json`（提取 `session_id` 并通过 `--resume` 续跑）   |
| `PeonyAI.PiAgent`       | `AddPeonyAIPiAgent()`       | 无（Node/TS 生态）            | 进程外子进程对接 `pi --mode rpc`（JSON-RPC over stdio）                                                          |
| `PeonyAI.Antigravity`   | `AddPeonyAIAntigravity()`   | 无（暂无公开 SDK）            | 先保留适配器占位与可用性探测，待官方开放 CLI / ACP 协议后接入                                                    |
| `PeonyAI.XXXXX`         | `AddPeonyAI<Name>()`        | 按需                          | 实现 `IAgentAdapter`（或复用 ACP / Stdio JSON-RPC 基座）并注册后自动出现在前端切换列表中                         |

#### 无官方 .NET SDK 时的行业最佳实践（统一进程基座）

主流桌面端（Zed、JetBrains、VS Code、Codex App）对接外部 Agent 均采用 **Out-of-Process Protocol over Stdio**（而非解析终端 PTY 文本或强绑定 Node 运行时）。在 Phase 4 落地适配器时，统一封装以下公共能力：

1. **Stdio 协议基座（JSON-RPC / JSONL / ACP）**：`stdout` 严格只读结构化 JSON 帧并映射为 `AgentRunEvent`，`stderr` 独立异步读取写入诊断日志，避免缓冲区满造成死锁。
2. **审批反转（Host-owned Approval）**：外部进程发起的工具/文件修改审批统一桥接到 `IApprovalBroker`，由前端弹出一致的内联确认卡片并回传结果。
3. **跨平台可执行文件探测**：桌面应用（尤其是 macOS `.app`）启动时系统 `PATH` 可能缺少 `/opt/homebrew/bin`、`~/.local/bin`、`~/.npm-global/bin` 等目录，探测器需自动补充常见安装路径并支持用户在设置中自定义可执行文件路径。
4. **整棵进程树回收与懒启动**：仅在用户选择对应运行时才按需启动子进程，取消任务或退出应用时统一执行 `Process.Kill(entireProcessTree: true)` 防止僵尸进程。
| `PeonyAI.XXXXX` | `AddPeonyAI<Name>()` | 实现 `IAgentAdapter` 并注册后自动出现在前端智能体切换器中 |

## 3. SQLite 数据模型（`peonyai.db`，WAL 模式）

```mermaid
erDiagram
    folders ||--o{ tasks : contains
    tasks ||--o{ task_events : records
    tasks ||--o{ file_changes : tracks
    tasks ||--o{ approvals : requests
    schedules ||--o{ schedule_runs : logs

    profiles {
        TEXT id PK
        TEXT name
        TEXT role
        TEXT tone
        TEXT bio
        INTEGER is_active
        TEXT updated_at
    }

    model_providers {
        TEXT id PK
        TEXT name
        TEXT provider_kind
        INTEGER endpoint_kind
        TEXT authentication_kind
        TEXT tenant_id
        TEXT subscription_id
        TEXT client_id
        TEXT base_url
        TEXT default_model
        INTEGER enabled
        TEXT updated_at
    }

    custom_agents {
        TEXT id PK
        TEXT name
        TEXT description
        TEXT accent_color
        TEXT model_provider_id
        TEXT model_id
        TEXT instructions
        TEXT skill_ids_json
        TEXT updated_at
    }

    folders {
        TEXT id PK
        TEXT name
        TEXT path UK
        TEXT created_at
        TEXT updated_at
    }

    tasks {
        TEXT id PK
        TEXT folder_id FK "可空；非空时仍随文件夹级联删除"
        TEXT title
        TEXT agent_id
        TEXT execution_mode
        TEXT status
        TEXT external_session_id
        TEXT created_at
        TEXT updated_at
    }

    task_events {
        INTEGER seq PK
        TEXT task_id FK
        TEXT event_type
        TEXT payload_json
        TEXT created_at
    }

    file_changes {
        TEXT id PK
        TEXT task_id FK
        TEXT relative_path
        TEXT change_type
        TEXT backup_blob_path
        TEXT diff_json
        INTEGER restored
        TEXT created_at
    }

    approvals {
        TEXT id PK
        TEXT task_id FK
        TEXT title
        TEXT preview
        TEXT status
        TEXT created_at
        TEXT resolved_at
    }

    skill_paths {
        TEXT id PK
        TEXT path UK
        INTEGER enabled
        INTEGER built_in
        TEXT created_at
    }

    mcp_servers {
        TEXT id PK
        TEXT name
        TEXT transport_type
        TEXT endpoint
        INTEGER enabled
        TEXT created_at
    }

    schedules {
        TEXT id PK
        TEXT name
        INTEGER trigger_kind
        TEXT trigger_time
        TEXT trigger_date
        INTEGER trigger_weekday_mask
        INTEGER trigger_day_of_month
        TEXT trigger_start_at
        INTEGER trigger_interval_minutes
        TEXT agent_id
        TEXT folder_id
        TEXT prompt
        INTEGER enabled
        TEXT last_run_summary
        TEXT updated_at
        TEXT time_zone_id
    }

    schedule_runs {
        TEXT id PK
        TEXT schedule_id FK
        TEXT task_id "可空，关联任务"
        TEXT status
        TEXT summary
        TEXT executed_at
    }
```

另设 `app_settings` 表（`key TEXT PRIMARY KEY, value_json TEXT`）保存界面语言、主题、技能与常用工具开关、外部连接状态；模型元数据保存在 `model_providers`，所有 API Key、客户端密钥值与连接 Token 仅经 Electron `safeStorage` 加密持久化。

`provider_kind` 保留原列名，以字符串保存四种 `ModelApiFormat`；新增整数列 `endpoint_kind` 保存 `ModelEndpointType`。`authentication_kind` 为 `ApiKey`、`AzureCli`、`ClientSecret`、`None` 或 `DefaultAzureCredential`，HTTP 省略认证方式时仍按 `ApiKey` 处理；`tenant_id`、`subscription_id` 与 `client_id` 可为空。桌面端新建 Azure 配置时预选 `DefaultAzureCredential`，不接受这些身份字段。Azure CLI 可指定租户 ID 和订阅 ID；客户端密钥认证必须指定租户 ID、客户端 ID，并提交密钥值，不接受订阅 ID。Entra 认证仅用于 Azure，None 仅用于自定义非 Gemini 服务；其他支持组合使用 API Key。

三种数据库 Provider 分别使用 EF CLI 从当前模型生成 `InitialWorkspace`，模型配置的协议格式、端点类型和认证方式均以字符串存储。当前版本不提供旧开发数据库的原地升级、旧枚举转换或旧格式回滚；需要重建旧开发库时须另行确认，不自动删除本机数据库或安全存储。边界见[模型协议实施范围](../04-implementation/model-api-formats/scope.md#4-当前数据模型与初始迁移)。

秘密沿用 `model:{providerId}` 安全存储键，通过 `PUT /api/models/providers/{id}/secret` 的 `{ "secret": "..." }` 请求写入宿主进程内存，空值清除；响应只返回 `providerId` 与 `hasSecret`，不回显秘密。桌面端在本地服务首次连通或恢复后同步加密存储中的秘密；切换认证方式或 Entra 身份时清除旧凭据并失效 Azure 客户端缓存。Azure CLI 和 Azure 默认凭据不需要保存秘密。安全存储不可用或 Linux 使用 `basic_text` 后端时拒绝保存，不使用明文降级。

## 4. 本地 HTTP + SSE API 契约

本地宿主默认监听 `127.0.0.1:<port>`，除 `/health` 外所有 `/api/*` 请求均校验 `X-PeonyAI-Token`。

| 分组           | 方法与路径                                                                                                                                                             | 说明                                                    |
| -------------- | ---------------------------------------------------------------------------------------------------------------------------------------------------------------------- | ------------------------------------------------------- |
| 健康检查       | `GET /health`                                                                                                                                                          | 返回服务状态、版本与数据库路径                          |
| 智能体         | `GET /api/agents`                                                                                                                                                      | 列出内置、自定义与外部智能体及本机可用性                |
| 自定义智能体   | `POST /api/agents/custom` / `PUT /api/agents/custom/{id}` / `DELETE /api/agents/custom/{id}`                                                                           | 创建、编辑、删除自定义智能体                            |
| 文件夹         | `GET /api/folders` / `POST /api/folders` / `DELETE /api/folders/{id}`                                                                                                  | 管理常用本地文件夹                                      |
| 文件浏览       | `GET /api/folders/{id}/files`                                                                                                                                          | 列出文件夹内文件（供输入框引用文件）                    |
| 任务           | `GET /api/tasks` / `POST /api/tasks` / `POST /api/tasks/{id}/messages` / `POST /api/tasks/{id}/cancel`                                                                 | 任务列表、创建启动、多轮追问、取消执行                  |
| 对话管理       | `PUT /api/tasks/{id}/title` / `PUT /api/tasks/{id}/pin` / `DELETE /api/tasks/{id}` | 重命名、设置或取消置顶、永久删除本地对话 |
| 会话目录       | `PUT /api/tasks/{id}/workspace` | 保存下一条消息使用的目录 |
| 回复操作       | `POST /api/tasks/{id}/replies/{replySeq}/regenerate` / `PUT /api/tasks/{id}/replies/{replySeq}/feedback` | 重新生成文本备选、保存或清除单条回复的本机反馈 |
| 实时流         | `GET /api/tasks/{id}/events`                                                                                                                                           | SSE 订阅任务实时事件流（支持 `afterSeq` 断线续传）      |
| 审批           | `POST /api/approvals/{approvalId}`                                                                                                                                     | 提交确认决策（`allow_once` / `allow_session` / `deny`） |
| 成果与恢复     | `GET /api/tasks/{id}/artifacts` / `GET /api/tasks/{id}/changes` / `POST /api/tasks/{id}/restore`                                                                       | 获取成果、文件改动差异与单文件/全部恢复                 |
| 技能与目录     | `GET /api/skills` / `POST /api/skills/rescan` / `POST /api/skills/paths` / `PATCH /api/skills/paths/{id}` / `DELETE /api/skills/paths/{id}`                            | 多路径 Skill 目录管理、重新扫描与技能开关               |
| 工具与连接     | `GET /api/tools` / `PATCH /api/tools/{id}` / `GET /api/connectors` / `PATCH /api/connectors/{id}`                                                                      | 常用工具与外部连接开关                                  |
| MCP 服务       | `GET /api/mcp` / `POST /api/mcp` / `POST /api/mcp/{id}/test` / `PATCH /api/mcp/{id}` / `DELETE /api/mcp/{id}`                                                          | MCP 服务增删改查、连通性测试与工具探测                  |
| 定时任务       | `GET /api/schedules` / `POST /api/schedules` / `DELETE /api/schedules/{id}` / `POST /api/schedules/{id}/run` / `GET /api/schedules/runs` / `GET /api/schedules/runs/active` | 定时计划 CRUD、立即运行、历史记录与活动执行 |
| 个人资料与设置 | `GET /api/profiles` / `PUT /api/profiles/{id}` / `GET /api/settings` / `PUT /api/settings`                                                                             | 个人资料多身份切换、模型配置与文件安全设置              |

- 自有 REST 响应提供 `X-Request-Id`，有链路活动时也提供 `X-Trace-Id`，与 `ProblemDetails` 正文中的标识一致。SSE 和 Anthropic 兼容协议不参与此约定。
- 自有 REST 不带 `api-version` 请求头时保留原有响应契约；发送 `api-version: 2026-12-20` 后，原本无正文的 `400`、`404`、`415` 转为本地化 `application/problem+json`，已有业务错误码不变。不支持的版本返回 `400` 和 `api.unsupported_version`。开发环境可在同一宿主令牌保护下读取 `/openapi/legacy.json` 和 `/openapi/2026-12-20.json`。
- `GET /api/tasks/page` 接受 `pageNumber`（从 1 开始，默认 1）和 `pageSize`（1 至 100，默认 20），返回 `items`、`totalCount`、页码和页大小等分页信息。列表先全局排列置顶对话，按 `pinOrder` 降序，其余按更新时间、任务 ID 降序，再分页。`GET /api/tasks` 使用相同顺序，仍返回数组。存量对话默认不置顶。
- 重命名接受 `{"title":"新标题"}`，修剪后须为 1 至 120 个 UTF-16 代码单元；不改变最近活动时间或置顶顺序。置顶请求须显式传 `{"pinned":true}` 或 `{"pinned":false}`，前者分配最新顺序，后者清除顺序。后续活动不改变已保存的置顶顺序。
- 三项对话管理操作成功返回 `204`，对话不存在返回 `404`，请求无效返回 `400`。排队、运行、等待审批或重新生成中的对话删除返回 `409` 和 `task.delete_unavailable`。成功删除后，关联的事件、审批和文件变更记录一并删除，对应事件流结束。工作目录、备份、外部原生会话和定时执行历史不受影响。
- `POST /api/tasks` 省略 `folderId` 或传 `null` 会创建纯文本对话；显式传入不存在的目录 ID 返回 `404`，不会降级为普通对话。无文件夹的创建和追问不能带附件，创建也不能使用外部 Agent 或直接代办。此类请求返回 `400` 和 `task.workspace_required`。
- `PUT /api/tasks/{id}/workspace` 必须显式传 `folderId`，`null` 表示清除。目录不存在返回 `404`。外部 Agent 可换到另一个目录，但暂不能清除，传 `null` 返回 `400` 和 `task.workspace_required`。任务详情返回 `workspaceFolderId` 和 `hasWorkspaceHistory`；`folderId` 仍表示创建时的目录。追问可携带 `expectedWorkspace: { folderId }`；与宿主选择不一致时返回 `409` 和 `task.workspace_changed`、不启动新一轮。省略 `expectedWorkspace` 时沿用服务端选择。
- 目录选择和文件变更归属保存在现有事件流；用户消息事件记录执行使用的目录。历史成果预览和按条、批量恢复使用原目录，旧记录回退到创建时的目录。不迁移文件或修改数据库表结构。
- 纯文本对话仅向模型发送用户正文、已完成的原始回复和所选 Agent 的文本指令；备选回复、反馈及文件或工具事件不进入模型上下文。任务仍使用原有状态、SSE、取消和事件存储。数据库增量迁移保留既有目录关联和任务事件；存在未绑定对话时不得降级到目录必填的旧结构。
- `replySeq` 是当前任务中已完成文本回复的完成事件序号。重新生成接受内置和自定义 Agent 的最新一轮，返回 `202`；任务或回复不存在返回 `404`，运行中、历史轮次或外部 Agent 返回 `409`。SSE 先发 `ReplyRegenerationStartedEvent`（包含 `questionSeq`），再发文本及结束事件，不追加用户消息或覆盖原回复。
- 桌面端按回复投影 SSE 事件：执行中复用 Peony AI Loading；同一回复内同 ID 的工具更新同一行，成功默认折叠，失败默认展开。清除待办只隐藏当前对话的对应快照，下一次快照仍会显示，不回写宿主。原始和备选回复分别保存成功摘要；完成时间取宿主 UTC 时间，耗时用单调时钟。内置执行器优先显示模型报告的名称，若未报告则使用所选模型；只有各调用的用量都完整时才汇总 Token，合法的 `0` 保留。外部运行时未提供的数据标为「未提供」，没有摘要的旧记录保持原样。事件使用现有存储，无需迁移。
- 反馈接受 `{"feedback":"like"}`、`dislike` 或 `none`，成功返回 `204`，无效值返回 `400`，找不到回复返回 `404`。`ReplyFeedbackChangedEvent` 携带 `replySeq` 和 `feedback`，同一回复以最后一条为准；只写本地事件，不改变任务记录。
- 自定义智能体创建和更新均要求名称非空白；失败时返回 `400` 和 `agent.name_required`，不写入数据。原请求及成功响应字段不变。

## 5. Electron 进程边界与启动时序

发布版窗口不等待迁移和 API 启动。API 成功绑定回环端点后，只在子进程标准输出报告实际地址；令牌只通过既有环境变量和 preload 桥接传递。重试期间不复用旧地址或重复启动子进程。开发端口约定见[联合开发](../../src/app/README.md#联合开发)。

```mermaid
sequenceDiagram
    participant User as 用户
    participant Main as Electron Main
    participant Host as 内嵌 PeonyAI (.NET 11)
    participant UI as Electron Renderer

    User->>Main: 启动 Peony AI
    Main->>UI: 打开窗口，注册连接状态与重试 IPC
    Main->>Main: 运行 Migrator，生成启动 Token
    Main->>Host: 启动 API（127.0.0.1:0、Token、DataDir）
    alt 监听成功
        Host-->>Main: 通过子进程输出报告实际地址
        UI->>Main: 获取当前地址和 Token
        UI->>Host: GET /health 与受鉴权保护的业务请求
    else 启动失败
        UI->>Main: 获取失败状态，用户可重试
    end
    User->>Main: 退出应用
    Main->>Host: 发送 SIGTERM 优雅停止并回收子进程树
```

## 6. 桌面端 UI 规范（与原型对齐）

支持浅色 / 深色模式与 `zh-CN` / `en-US` 双语，所有轻提示统一显示在右下角。

- **全局提示条**：位于主内容顶部，不随页面滚动；可按编号更新并选择持续、超时关闭、允许关闭或提供操作。启动和断连状态在所有页面可见，检测恢复后自动移除。
- **最左侧固定一级图标栏（60px）**：
  - 顶部：Peony AI 品牌图标
  - 主导航（icon + tooltip）：**主页**、**技能和工具**、**定时任务**、**设置**
  - 底部固定：**语言切换（EN / 中）**、**深浅主题切换**、**用户头像**（点击直达个人资料）
- **主页**：
    - 可收起任务列表（256px）：`+ 新建任务 (⌘N)` + 分页对话列表。行内「⋯」提供重命名、置顶或取消置顶、删除。置顶后回到第一页，不切换正在查看的对话；确认删除当前对话后回到新建对话，删除其他对话保留当前查看项。
    - 主任务画布：对话消息、可折叠步骤、内联确认卡片、成果快捷芯片及底部悬浮输入框。新建时默认「不使用文件夹」。所有 Agent 可选择、更换或添加目录，保存后对下一条消息生效并清除旧目录附件。Peony Agent 和应用内自定义 Agent 也可清除目录；无文件夹时隐藏文件引用与协作模式，有历史文件时仍可打开成果抽屉。外部 Agent 跨目录时在同一对话用已有文字接续，并提示旧目录状态未传递。
    - 输入区显示执行状态；对话执行、等待确认或重新生成时，停止按钮取代发送按钮。停止使用原有任务取消接口，收到结束结果后恢复发送，保留输入框草稿和聊天记录。
    - 工作区任务的右侧按需抽屉（368px，默认收起）：`成果预览`（Markdown / 表格 / 用默认应用打开）与 `文件改动`（Diff / 单文件与全部恢复原样）。普通对话不提供此入口。
- **技能和工具**（左侧二级菜单 210px + 右侧全页）：
  - `技能列表` / `技能目录`（多路径增删与启停）/ `常用工具`（系统内置 Tools）/ `MCP 服务`（添加 Stdio 或 HTTP、测试、启停、移除）/ `外部连接`
- **定时任务**（左侧二级菜单 210px + 右侧全页）：
    - `全部计划` / `运行中` / `已暂停` / `执行记录`。计划可新建、立即运行、启停与删除；「运行中」只显示当前宿主正在执行的计划任务，有任务关联的记录可打开主页查看完整回复与成果。
- **设置**（左侧二级菜单 210px + 右侧全页）：
    包含 `个人资料`（本地用户信息与多身份切换）、`智能体`（卡片管理 + 双栏自定义 Agent 设计工坊与实时预览）、`模型与密钥`（独立选择 API 格式、服务类型与认证方式）、`文件安全`和 `后端服务`（只读状态、诊断和检测连接）。

## 7. 实施分期

1. **Phase 1（骨架与数据层）**：建立 `PeonyAI.Abstractions`、`PeonyAI` 及外部运行时项目拓扑、SQLite WAL 存储、本地用户信息与核心 REST + SSE 接口。
2. **Phase 2（内置 `Peony Agent` 与多模型 Provider）**：基于 MAF Harness Agent 落地 `Peony Agent` 与自定义 Agent、OpenAI Responses / Azure OpenAI v1 Responses / Claude Messages / Chat Completion 兼容接口工厂、系统内置 Tools 扩展框架、审批代理与文件备份恢复。
3. **Phase 3（桌面端全量接入）**：将 [prototypes/peonyai-workbench/](../../prototypes/peonyai-workbench/index.html) 完整迁入 `src/app/desktop`（React 19 + Zustand + SSE + 双语/深浅主题），联调全部四大一级视图。
4. **Phase 4（外部运行时、本机 Skills / MCP 与定时任务）**：落地 Codex / Claude Code / GitHub Copilot / Pi Agent / Google Antigravity 适配器、多路径 `SkillDirectoryScanner`、`McpClientManager` 与 `ScheduleRunnerService`。
5. **Phase 5（三平台打包与验收）**：完成 Windows（x64 `.exe`）、Linux（x64 `.AppImage` / `.deb` / `.rpm`）、macOS（arm64 / x64 `.dmg` / `.zip`）自包含打包、核心单元测试与端到端冒烟验证。

## 8. 决策更新

- **2026-12-22，Azure 默认凭据**：桌面端新建 Azure 配置默认选用 `DefaultAzureCredential`，既有配置和显式 Azure CLI 逻辑不变。复用 SDK 凭据链、Azure 请求认证和安全错误提示；仅向三个官方公有云资源域名发送令牌，不跟随重定向，不保存应用密钥或身份字段。新增认证名称使用已有字符串列。该决策取代此前不开放自动凭据链的限制，边界与验证见[实施范围](../04-implementation/model-api-formats/scope.md#8-azure-默认凭据)。

- **2026-12-14，模型格式与认证独立组合**：以 `ModelApiFormat` 与 `ModelEndpointType` 替代模型配置的旧 `ModelProviderType`，HTTP 字段为 `apiFormat`、`endpointType`、`authenticationMethod`，输出字符串并兼容数字输入，不保留旧 `type` 别名；其他业务的 `type` 字段不变。四种协议策略通过官方 SDK 返回 IChatClient，独立认证策略在每次请求及重试时获取令牌或应用密钥，连接解析器组合端点规则，不按 Claude、DeepSeek 等模型名分派。Azure 支持 Chat Completions、Responses、Messages 的配置组合，不表示所有部署均支持。连接测试及安全错误映射归 ModelProviderService。协议、端点或地址变更保留密钥；认证方式或身份元数据变更清除旧秘密并使认证缓存失效。旧数据库通过增量迁移明确转换，无法无损回退时拒绝回滚。该决策取代下方历史记录中的模型字段和 Azure 专用协议策略设计；验证证据与真实服务缺口见 [实施范围](../04-implementation/model-api-formats/scope.md#7-决策更新)。

- **2026-12-10，领域仓储直接注入**：移除聚合存储层，应用服务只依赖所需仓储，Provider 直接注册公共 CRUD 实现与迁移器。启动初始化由 `DatabaseMigrator` 和官方种子回调负责；健康信息中的数据库位置由 API 配置装配提供，不读取仓储或暴露连接凭据。保留 Upsert 存在性判断和必要原子批量保存；目录规范化、内置技能保护、身份激活与任务初态等业务规则由现有服务负责。
- **2026-12-10，EF 工作区持久化**：CRUD 统一在 `PeonyAI.Persistence.EntityFrameworkCore`；三个 Provider 提供 options 注入上下文、表名与原生类型映射、设计时工厂及独立迁移。API 默认 SQLite，可通过宿主配置选择 SQL Server/PostgreSQL，在监听前先迁移再初始化缺失种子。切换数据库不自动搬迁数据；旧业务表无 EF 迁移历史时拒绝接管，保留原数据。SQL Server 使用原生 `json`，应用设置的原始 JSON 文本包装为单元素字符串数组以兼容标量；PostgreSQL 使用 `jsonb`。不引入多租户、通用种子贡献者或额外审批持久化契约。配置与迁移操作见 [应用与开发编排](../../src/app/README.md#工作区数据库)。
- **2026-12-08，内置 Harness 与推理工具调用**：Peony Agent 和应用内自定义 Agent 使用 `Microsoft.Agents.AI.Harness` 的 `HarnessAgent`，保留函数工具循环、会话历史与待办能力。文件工具继续由 `PeonyFolderTools` 提供，经过 `FileGuardService`、协作模式审批和备份；关闭默认文件记忆、远程搜索、模式切换与自动技能发现，避免绕过现有安全边界或应用内技能选择。内置 OpenAI 调用使用 Responses，Azure OpenAI 使用资源根地址下的 `/openai/v1/responses`，部署名称放在 `model` 字段，保留三种显式认证及订阅/租户校验；OpenAI-compatible 保持 Chat Completions，Claude 保持 Messages。不以关闭模型推理替代协议修复。当前 Harness 1.28.0 与 MAF 1.29.0 已验证兼容；OpenAI SDK 2.15.0 的 Responses/认证策略仍标记为实验 API，仅在客户端构造方法内允许 `OPENAI001`，后续依赖变更须重跑工具往返测试。增加可选真实 Azure CLI 临时文件读取验证，证明模型执行工具而非仅完成无工具连接探测。
- **2026-12-08，Azure OpenAI 认证**：本轮仅接入 API Key、复用 `az login` 的 Azure CLI、Entra ID 客户端密钥三种显式认证，不实现或预留 Workload Identity、Managed Identity 与自动凭据链。资源端点使用 HTTPS 根地址，模型字段表示部署名称。Azure 访问通过核心层 SDK 实现；外部 Agent 通过本地 HTTP 兼容桥访问，不接收 Azure 密钥或身份凭据。
- **2026-12-08，Azure CLI 多账号选择**：模型配置增加可选 `subscriptionId`，持久化为 `subscription_id`。指定订阅时仅向 Azure CLI 传入订阅选择，不同时传入租户参数，不改变默认订阅；若同时配置租户 ID，则在内存中核对令牌的 `tid`，不匹配时拒绝请求。未指定订阅时保持原有租户选择行为。桌面端支持订阅保存与编辑回填，Azure CLI 不要求 API Key。
- **2026-12-08，枚举语义与 HTTP 协议**：模型协议类型、认证方式、智能体来源与成果类型分别使用 `ModelProviderType`、`ModelAuthenticationMethod`、`AgentOrigin`、`ArtifactType`。内部属性同步采用 `Type`、`AuthenticationMethod`、`Origin`；自有 HTTP JSON 字段统一为 `type`、`authenticationMethod`、`origin`，不保留旧字段别名。HTTP 接口枚举统一输出字符串并兼容数字输入；持久化事件的枚举序列化方式不变。前后端需同步更新。ACP 权限选项在内部使用 `Behavior`，第三方协议原始字段 `kind` 保持不变；SQLite 列名和已存枚举成员值保持不变。桌面端时间线与原型成果使用 `type`，原型差异行使用 `changeType`。
