---
id: detailed-design-peonyai-local-workbench
stage: H3
status: draft
authors:
  - name: GitHub Copilot
    role: agent
reviewers: []
created: 2026-12-05
updated: 2026-12-05
upstream:
  - REQ-peonyai-local-workbench
  - architecture-peonyai-local-workbench
---

# Peony AI · 详细设计（v2 本地工作台）

> 本文档细化核心抽象契约、SQLite 数据模型、本地 HTTP/SSE 接口、Electron 进程协作以及新版三栏工作台 UI 规范。`status` 与 `reviewers` 由 Owner 人工确认，AI 不代签。

## 1. 核心抽象层设计（`PeonyAI.Abstractions`）

### 1.1 目录结构

```text
src/core/PeonyAI.Abstractions/
├── PeonyAI.Abstractions.csproj
├── Runtimes/
│   ├── IAgentRuntime.cs
│   ├── RuntimeDescriptor.cs
│   ├── RuntimeAvailability.cs
│   ├── RuntimeCapabilities.cs
│   ├── AgentRunRequest.cs
│   ├── AgentRunEvent.cs
│   └── PermissionMode.cs
├── Approvals/
│   ├── IApprovalBroker.cs
│   ├── ApprovalRequest.cs
│   └── ApprovalDecision.cs
└── Workspaces/
    ├── WorkspaceInfo.cs
    ├── ArtifactInfo.cs
    └── FileChangeRecord.cs
```

### 1.2 核心接口与契约

#### `IAgentRuntime`

- `RuntimeDescriptor Descriptor { get; }`：返回 `Id`（如 `maf`、`codex`、`claude-code`、`github-copilot`）、展示名、类型（`Builtin` / `ExternalCli`）及能力标记（`SupportsStreaming`、`SupportsApproval`、`SupportsSessionResume`）。
- `Task<RuntimeAvailability> CheckAvailabilityAsync(CancellationToken cancellationToken = default)`：探测当前 Runtime 是否就绪，返回 `IsAvailable`、检测到的版本号与不可用原因/安装提示。
- `IAsyncEnumerable<AgentRunEvent> RunAsync(AgentRunRequest request, CancellationToken cancellationToken = default)`：以统一流式事件执行任务，由宿主消费事件、写入 SQLite 并推送给前端。

#### `AgentRunRequest`

| 字段 | 类型 | 说明 |
| --- | --- | --- |
| `TaskId` | `Guid` | 当前任务 ID |
| `WorkspacePath` | `string` | 已规范化的本机工作区绝对路径 |
| `Prompt` | `string` | 本轮用户输入 |
| `PermissionMode` | `PermissionMode` | `Plan`（只读）/ `AutoEdit`（工作区编辑）/ `FullAuto`（全自动） |
| `ModelId` | `string?` | 指定模型 ID（主要用于内置 MAF Runtime） |
| `ExternalSessionId` | `string?` | 外部 Runtime 的会话 ID，用于多轮续跑 |
| `ContextPaths` | `IReadOnlyList<string>` | 用户通过 `@` 显式引用的文件或目录相对路径 |

#### `AgentRunEvent`（多态事件流）

| 事件类型 | 关键载荷 | 用途 |
| --- | --- | --- |
| `TextDelta` | `Delta` | 助手正文流式增量 |
| `PlanUpdated` | `Steps[]`（标题、状态） | 更新任务执行计划进度条 |
| `ToolCallStarted` | `CallId`、`ToolName`、`ArgumentsSummary` | 展示正在执行的工具/命令卡片 |
| `ToolCallCompleted` | `CallId`、`IsSuccess`、`OutputSummary` | 更新工具卡片结果与耗时 |
| `ApprovalRequired` | `ApprovalId`、`ActionType`、`Summary`、`TargetPath`、`Command` | 暂停并弹出审批卡片 |
| `ArtifactProduced` | `Path`、`Kind`（markdown/table/image/pdf/file）、`ChangeType` | 通知右侧产物与变更面板刷新 |
| `SessionBound` | `ExternalSessionId` | 记录外部 Runtime 会话 ID |
| `RunCompleted` | `Summary`、`Usage` | 标记本轮完成 |
| `RunFailed` | `ErrorCode`、`Message` | 标记执行失败 |

#### `IApprovalBroker`

- `Task<ApprovalDecision> RequestApprovalAsync(ApprovalRequest request, CancellationToken cancellationToken = default)`：工具或适配器调用后挂起等待用户决策。
- `bool SubmitDecision(Guid approvalId, ApprovalDecision decision)`：由 HTTP 审批端点唤醒等待中的任务。

## 2. 外部 Runtime 适配器规范

各适配器项目只依赖 `PeonyAI.Abstractions`，并通过静态扩展方法注册：

| 项目 | 扩展方法 | 默认命令与协议 |
| --- | --- | --- |
| `PeonyAI.Codex` | `AddPeonyAICodex()` | `codex exec --json`（后续可扩展 `codex app-server` 双向审批） |
| `PeonyAI.ClaudeCode` | `AddPeonyAIClaudeCode()` | `claude -p --verbose --output-format stream-json`（支持 `--resume`） |
| `PeonyAI.GithubCopilot` | `AddPeonyAIGithubCopilot()` | `copilot` CLI / ACP 协议桥接 |
| `PeonyAI.XXXXX` | `AddPeonyAI<Name>()` | 实现 `IAgentRuntime` 并注册即可自动出现在前端切换列表 |

## 3. SQLite 数据模型（`peonyai.db`）

```mermaid
erDiagram
    workspaces ||--o{ tasks : contains
    tasks ||--o{ task_events : records
    tasks ||--o{ file_checkpoints : tracks
    tasks ||--o{ approvals : requests

    workspaces {
        TEXT id PK
        TEXT name
        TEXT path UK
        TEXT created_at
        TEXT updated_at
    }

    tasks {
        TEXT id PK
        TEXT workspace_id FK
        TEXT title
        TEXT runtime_id
        TEXT permission_mode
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

    file_checkpoints {
        TEXT id PK
        TEXT task_id FK
        TEXT relative_path
        TEXT change_type
        TEXT backup_blob_path
        INTEGER rolled_back
        TEXT created_at
    }

    approvals {
        TEXT id PK
        TEXT task_id FK
        TEXT action_type
        TEXT summary
        TEXT status
        TEXT created_at
        TEXT resolved_at
    }
```

另设 `settings` 表（`key TEXT PRIMARY KEY, value_json TEXT`）保存模型提供方非敏感配置（BaseUrl、默认模型、默认 Runtime、界面偏好）；API Key 仅保存在 Electron `safeStorage`，通过内存注入或受控本地配置传递给宿主。

## 4. 本地 HTTP + SSE API 契约

本地宿主默认监听 `127.0.0.1:<port>`，所有 `/api/*` 请求须携带 `X-PeonyAI-Token`。

| 方法与路径 | 说明 |
| --- | --- |
| `GET /healthz` | 健康检查（返回状态、版本、数据库路径） |
| `GET /api/runtimes` | 列出全部已注册 Runtime 及其本机可用性 |
| `GET /api/workspaces` | 列出已绑定工作区 |
| `POST /api/workspaces` | 绑定本地目录（校验目录存在） |
| `DELETE /api/workspaces/{workspaceId}` | 移除工作区绑定（不删除本机文件） |
| `GET /api/workspaces/{workspaceId}/files` | 列出工作区文件树（供 `@` 引用与目录浏览） |
| `GET /api/workspaces/{workspaceId}/tasks` | 列出工作区任务列表 |
| `POST /api/workspaces/{workspaceId}/tasks` | 创建并启动任务（指定 `prompt`、`runtimeId`、`permissionMode`） |
| `POST /api/tasks/{taskId}/messages` | 在已有任务中继续追问 |
| `GET /api/tasks/{taskId}/events` | SSE 订阅任务实时事件流（支持 `afterSeq` 断线续传） |
| `POST /api/tasks/{taskId}/cancel` | 取消正在运行的任务并回收子进程 |
| `POST /api/approvals/{approvalId}` | 提交审批决策（`allow_once` / `allow_session` / `deny`） |
| `GET /api/tasks/{taskId}/changes` | 获取任务产物与文件变更清单（含文本 Diff） |
| `POST /api/tasks/{taskId}/rollback` | 回滚任务全部或指定文件变更 |
| `GET /api/settings` / `PUT /api/settings` | 读写本地非敏感配置与模型列表 |

## 5. Electron 进程边界与启动时序

```mermaid
sequenceDiagram
    participant User as 用户
    participant Main as Electron Main
    participant Host as 内嵌 PeonyAI (.NET 11)
    participant UI as Electron Renderer

    User->>Main: 启动 Peony AI
    Main->>Main: 分配 127.0.0.1 随机端口 + 随机 Token
    Main->>Host: spawn PeonyAI (传入端口、Token、ParentPID、DataDir)
    loop 轮询就绪
        Main->>Host: GET /healthz
    end
    Host-->>Main: 200 OK
    Main->>UI: 打开主窗口，通过 preload 注入 baseUrl + token
    UI->>Host: GET /api/runtimes & GET /api/workspaces
    User->>Main: 退出应用
    Main->>Host: 发送 SIGTERM 优雅停止并回收子进程
```

## 6. 新版三栏工作台 UI 规范

界面采用克制、高信息密度的现代工作台风格（参考 Codex App / Claude Code Desktop），支持浅色与深色模式，以及 `zh-CN` / `en-US` 双语。

### 6.1 布局分区

- **左栏（工作区与任务，约 248px，可折叠）**：
  - 顶部：品牌标识 + 当前工作区切换下拉框（支持“打开本地文件夹”弹窗）
  - 中部：“新建任务”主按钮 + 当前工作区任务列表（按状态展示运行中动画点 / 待审批徽标 / 已完成）
  - 底部：全局设置入口（模型与 API Key、Runtime 状态、Skills & MCP、外观与语言）
- **中栏（任务执行流，自适应主区）**：
  - 顶栏：任务标题 + 当前 Runtime 切换器 + 权限模式切换（Plan / Auto-Edit / Full-Auto）+ 停止按钮
  - 计划条（有 Plan 时吸顶显示）：可展开查看步骤完成度
  - 消息与执行时间线：用户消息、助手 Markdown 回复、可折叠工具调用卡片、内联审批确认卡片
  - 底部输入区：多行输入框、`@文件/目录` 补全菜单、附件/文档拖拽、发送/停止按钮
- **右栏（产物与检查器，约 360px，可拖拽调宽/收起）**：
  - `Artifacts` 页签：直接预览生成的 Markdown 报告、CSV/XLSX 表格预览、图片/图表、PDF
  - `Changes` 页签：新增/修改/删除文件树、内联 Diff 对比、单文件/整任务**一键回滚**、“在访达/资源管理器中显示”与“用默认应用打开”
  - `Logs` 页签：脚本与外部 CLI 原始终端输出流

## 7. 实施分期

1. **阶段 1（多项目骨架与抽象层）**：建立 `PeonyAI.Abstractions`、`PeonyAI`、`PeonyAI.Codex`、`PeonyAI.ClaudeCode`、`PeonyAI.GithubCopilot` 解决方案结构与统一 `IAgentRuntime` 契约。
2. **阶段 2（内置 MAF Runtime 与本地工具闭环）**：接入直连 LLM、工作区文件/搜索/文档/脚本工具、审批代理与 Checkpoint 回滚。
3. **阶段 3（新版三栏工作台 UI 与打包验证）**：完成三栏交互界面、SSE 实时流渲染、审批卡片、产物预览与 `mac-arm64` / `win-x64` 单包安装验证。
