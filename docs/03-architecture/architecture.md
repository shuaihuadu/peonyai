---
id: architecture-peonyai-local-workbench
stage: H2
status: draft
authors:
  - name: GitHub Copilot
    role: agent
reviewers: []
created: 2026-12-05
updated: 2026-12-06
upstream:
  - REQ-peonyai-local-workbench
downstream:
  - detailed-design-peonyai-local-workbench
---

# Peony AI · 架构设计

> 本文档定义 Peony AI 的总体架构、客户端双进程模型、.NET 11 多项目拓扑、可插拔多智能体边界、MCP/Skills/定时调度架构、安全边界与单安装包分发方案。`status` 与 `reviewers` 由 Owner 人工确认，AI 不代签。

## 1. 总体架构（客户端双进程模式）

与 Codex App、Claude Code Desktop、GitHub Copilot Agent Mode、Gemini CLI 等本机工作台一致，Peony AI 将 **Agent 编排循环、工具执行、文件备份、MCP 客户端、定时调度与会话持久化全部放在用户本机客户端**，仅大模型推理访问云端 API 或本机 Ollama。

客户端采用 **Electron 桌面壳 + 内嵌 .NET 11 自包含本地宿主（Sidecar）** 双进程架构，零 Docker、零外部数据库，用户安装单包即可运行。

```mermaid
flowchart TB
    subgraph Desktop["Electron 桌面端 (src/app/desktop)"]
        Renderer["React 19 + Vite + TypeScript<br/>固定图标栏 / 主页 / 技能和工具 / 定时任务 / 设置"]
        Preload["Preload (contextBridge)"]
        Main["Electron Main<br/>窗口 / 原生目录选择 / safeStorage 密钥 / shell.openPath / Sidecar 生命周期"]
        Renderer <--> Preload <--> Main
    end

    subgraph Host[".NET 11 内嵌本地宿主 (src/core/PeonyAI)"]
        Api["本地 HTTP + SSE 服务<br/>127.0.0.1 随机端口 + 启动 Token"]
        Orchestrator["任务编排 / 审批代理 / FileGuard 备份 / 定时调度 / Skill 扫描 / MCP 客户端"]
        Store["SQLite 本地库 (peonyai.db, WAL) + 本地备份目录"]
        Abs["PeonyAI.Abstractions<br/>IAgentAdapter / AgentRunEvent / IApprovalBroker"]
        Maf["内置智能体 Peony + 自定义智能体<br/>Microsoft Agent Framework + Microsoft.Extensions.AI"]
    end

    subgraph Adapters["可插拔外部智能体适配器"]
        Codex["PeonyAI.Codex"]
        Claude["PeonyAI.ClaudeCode"]
        Copilot["PeonyAI.GithubCopilot"]
        Future["PeonyAI.XXXXX (ACP / Gemini CLI / 其他)"]
    end

    Renderer -->|HTTP REST + SSE| Api
    Main -.->|spawn / healthz / kill| Api
    Api --> Orchestrator
    Orchestrator --> Store
    Orchestrator --> Abs
    Abs -.-> Maf
    Abs -.-> Codex
    Abs -.-> Claude
    Abs -.-> Copilot
    Abs -.-> Future
```

## 2. 后端项目拓扑（.NET 11）

后端统一使用 `.NET 11`（`net11.0`），采用**纯抽象层 + 本地宿主与默认实现 + 独立外部智能体适配器库**的清晰分层：

```text
src/core/
├── PeonyAI.Abstractions/       # 纯抽象层：IAgentAdapter、统一事件流、审批、工具/Skill/MCP 契约
├── PeonyAI/                    # 宿主与默认实现：MAF 内置 Peony、自定义智能体、定时任务、SQLite、HTTP/SSE API
├── PeonyAI.Codex/              # Codex 适配器（仅依赖 PeonyAI.Abstractions）
├── PeonyAI.ClaudeCode/         # Claude Code 适配器（仅依赖 PeonyAI.Abstractions）
├── PeonyAI.GithubCopilot/      # GitHub Copilot 适配器（仅依赖 PeonyAI.Abstractions）
└── PeonyAI.XXXXX/              # 未来可扩展的其他智能体适配器
```

### 2.1 依赖规则

1. **单向依赖**：所有 `PeonyAI.<Adapter>` 项目**只能引用 `PeonyAI.Abstractions`** 及自身所需的轻量化协议/进程辅助库，禁止反向引用 `PeonyAI` 或互相引用。
2. **宿主装配**：`PeonyAI` 引用 `PeonyAI.Abstractions` 和各适配器项目，通过 DI 扩展方法（`AddPeonyAICodex()`、`AddPeonyAIClaudeCode()`、`AddPeonyAIGithubCopilot()`）统一注册为 `IEnumerable<IAgentAdapter>`。
3. **MAF 隔离**：`Microsoft.Agents.AI.*` 仅存在于 `PeonyAI` 的内置智能体模块中，不向 `PeonyAI.Abstractions` 或外部智能体适配器泄漏。

## 3. 多智能体与扩展能力架构

### 3.1 内置智能体 `Peony` 与自定义智能体（MAF）

- 基于 `Microsoft.Agents.AI` + `Microsoft.Extensions.AI` 构建自主 Agent 循环。
- **模型直连层（`IChatClient`）**：直连 OpenAI、Anthropic、Azure OpenAI、本机 Ollama 及自定义 OpenAI 兼容端点，无需 LiteLLM 容器。
- **自定义智能体**：用户在「设置 → 智能体」双栏工坊中配置的名称、简介、配色、目标模型、工作说明与启用技能，运行时直接组装为定制版 MAF `AIAgent` 实例，并自动出现在主页的智能体切换器与定时任务选择器中。
- **内置知识工作工具集（`AIFunction`）**：
  - 文件夹安全读写工具（列目录、读文本、精准修改、写入、全文检索，强制路径边界校验）
  - 办公文档与表格工具（基于 `ClosedXML`、`DocumentFormat.OpenXml`、`PdfPig` 处理 CSV/XLSX/DOCX/PDF/Markdown）
  - 受控脚本执行工具（Python / Node / Shell，带工作目录限制、超时控制与审批拦截）
  - 联网检索与网页抓取工具（受「常用工具」开关控制）

### 3.2 多路径 Skills 与 MCP 服务架构

- **多路径 Skills 引擎**：支持用户在「技能和工具 → 技能目录」配置多个本地文件夹（默认 `~/.peonyai/skills`，可自由添加如 `~/.agents/skills` 等多路径）。扫描解析各目录下的 `SKILL.md`（YAML frontmatter + 正文指令），支持单独启停路径与单技能开关。
- **MCP 客户端**：在 `PeonyAI` 中集成官方 .NET MCP Client（`ModelContextProtocol`），支持 **本地进程（Stdio）** 与 **远程地址（Streamable HTTP / SSE）** 接入；已启用的 MCP 服务工具动态包装为 `AIFunction` 注入 MAF，并受同样的审批与安全边界约束。

### 3.3 外部智能体适配机制

每个外部智能体适配器负责三件事：

1. **可用性探测**：检测本机 CLI 可执行文件是否在 `PATH`（或用户自定义路径）中可用，返回版本与安装指引；未安装时仅在切换器中置灰，不影响内置 `Peony` 使用。
2. **进程托管与协议转换**：以绑定文件夹为 `WorkingDirectory` 启动子进程，将原生流式协议实时映射为统一 `AgentRunEvent`：
   - **Codex**：优先对接 `codex app-server`（JSON-RPC over stdio，支持双向流式与原生审批），必要时回退 `codex exec --json`。
   - **Claude Code**：对接 `claude -p --verbose --output-format stream-json`，透传 `--resume <session_id>` 支持多轮续跑。
   - **GitHub Copilot**：对接 Copilot CLI / Copilot SDK（ACP / JSON-RPC 流式桥接）。
3. **会话与进程树回收**：记录外部 `ExternalSessionId` 支持多轮追问；收到取消信号、超时或应用退出时统一 `Kill(entireProcessTree: true)`。

### 3.4 定时任务调度引擎

- 在 `PeonyAI` 宿主内运行 `BackgroundService`（`ScheduleRunnerService`），按分钟轮询到期计划（每天 / 工作日 / 每周 / 每月）。
- 到点或手动「立即运行」时，通过同一套 `IAgentAdapter.RunAsync` 管道执行任务，将结果写入目标文件夹并在 `schedule_runs` 中保存执行摘要；默认采用非阻塞的文件夹内安全编辑策略。

## 4. 本地存储与文件安全备份

- **SQLite 本地库（`Microsoft.Data.Sqlite` + WAL）**：位于用户数据目录（macOS `~/Library/Application Support/PeonyAI/peonyai.db`，Windows `%APPDATA%\PeonyAI\peonyai.db`），轻量无重型 ORM 启动开销，适合单文件自包含发布。
- **无 Git 依赖的文件备份与一键恢复（`FileGuardService`）**：
  - 任何修改或删除目标文件夹文件的操作前，按内容哈希将原文件备份到 `userData/checkpoints/<taskId>/`，并在 SQLite 记录 `file_changes` 与轻量 diff 摘要。
  - 用户点击单文件「恢复」或「全部恢复原样」时按逆序还原原文件或删除本次新建文件。

## 5. 前端与桌面端架构

- **Renderer（React 19 + Vite + TypeScript + Zustand）**：
  - 固定最左侧 `60px` 一级图标栏（主页 / 技能和工具 / 定时任务 / 设置；底部固定语言切换 / 主题切换 / 头像）。
  - 技能和工具、定时任务、设置均采用统一的「左侧二级菜单 + 右侧全页内容区」布局，无重型弹窗。
  - 所有反馈提示统一展示在右下角 Toast；固定 UI 文案通过 `zh-CN` / `en-US` 集中词典维护。
- **Main + Preload（Electron）**：
  - 保持 `contextIsolation: true`、`nodeIntegration: false`、`sandbox: true`。
  - 仅通过 `contextBridge` 暴露原生能力：系统目录选择、用默认软件打开文件/目录（`shell.openPath`）、系统钥匙串（`safeStorage`）读写密钥、获取本地宿主地址与启动 Token。
  - 托管内嵌 `.NET 11` 可执行文件生命周期：分配随机空闲端口与一次性 Token，轮询 `/healthz` 就绪后打开窗口；退出时优雅停止并清理子进程树。

## 6. 安全边界

1. **本机通信保护**：本地宿主仅绑定 `127.0.0.1` 随机端口，除 `/healthz` 外所有请求均校验 `X-PeonyAI-Token` 请求头，防止本机其他网页或进程越权调用。
2. **文件夹路径隔离**：所有文件工具强制规范化路径（`Path.GetFullPath`）并校验位于当前任务绑定文件夹根目录内，防止 `..` 路径穿越；跨目录访问必须走确认审批。
3. **凭据隔离**：模型 API Key 与外部连接 Token 仅通过 Electron `safeStorage`（macOS Keychain / Windows DPAPI）加密保存，按需注入本地宿主内存，不落明文配置或 SQLite。
4. **执行超时与防失控**：所有脚本、MCP 本地进程与外部 CLI 子进程均强制设置超时、取消令牌与进程树回收，避免僵尸进程。

## 7. 客户端打包与分发

- **后端自包含发布**：使用 `dotnet publish src/core/PeonyAI/PeonyAI.csproj -c Release -r <rid> --self-contained true -p:PublishSingleFile=true`（或 ReadyToRun），产出不依赖用户预装 .NET 11 的可执行文件。
- **Electron 集成**：通过 `electron-builder` 的 `extraResources` 将对应架构的 `PeonyAI` 发布产物打入安装包资源目录（不打入 `asar`）。
- **目标产物**：
  - macOS：`mac-arm64`（`.dmg` / `.zip`）与 `mac-x64` 分别构建（避免 Universal 合并原生 .NET 二进制冲突）
  - Windows：`win-x64`（NSIS `.exe` 安装包）
- **数据与升级分离**：应用更新仅替换程序本体，用户数据目录中的 SQLite、文件备份与配置保持向后兼容并自动迁移。
