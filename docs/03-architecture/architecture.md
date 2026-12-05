---
id: architecture-peonyai-local-workbench
stage: H2
status: draft
authors:
  - name: GitHub Copilot
    role: agent
reviewers: []
created: 2026-12-05
updated: 2026-12-05
upstream:
  - REQ-peonyai-local-workbench
downstream:
  - detailed-design-peonyai-local-workbench
---

# Peony AI · 架构设计（v2 本地工作台）

> 本文档定义 Peony AI v2 的总体架构、项目拓扑、插件式 Runtime 边界、安全模型与客户端打包方案。`status` 与 `reviewers` 由 Owner 人工确认，AI 不代签。

## 1. 总体架构

Peony AI 采用 **Electron 桌面前端 + 内嵌 .NET 11 自包含本地宿主（Sidecar）** 架构，零 Docker、零外部数据库，用户安装单包即可运行。

```mermaid
flowchart TB
    subgraph Desktop["Electron 桌面客户端 (src/app/desktop)"]
        Renderer["React 19 + Vite + TypeScript<br/>三栏任务工作台 / 审批卡片 / 产物与变更预览"]
        Preload["Preload (contextBridge)"]
        Main["Electron Main<br/>窗口 / 原生目录选择 / safeStorage 凭据 / Sidecar 生命周期"]
        Renderer <--> Preload <--> Main
    end

    subgraph Backend[".NET 11 内嵌本地宿主 (src/core/PeonyAI)"]
        Api["本地 HTTP + SSE 服务<br/>127.0.0.1 随机端口 + 启动 Token"]
        Orchestrator["任务调度器 / 审批代理 / Checkpoint 引擎"]
        Store["SQLite 本地库<br/>Workspaces / Tasks / Events / Checkpoints / Settings"]
        Abs["PeonyAI.Abstractions<br/>IAgentRuntime / AgentRunEvent / IApprovalBroker"]
        Maf["内置默认 Runtime (Microsoft Agent Framework)<br/>Direct LLM + 工作区工具 + MCP + Skills"]
    end

    subgraph Plugins["可插拔外部 Runtime 适配器"]
        Codex["PeonyAI.Codex"]
        Claude["PeonyAI.ClaudeCode"]
        Copilot["PeonyAI.GithubCopilot"]
        Future["PeonyAI.XXXXX (ACP / 其他 CLI)"]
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

后端统一使用 `.NET 11`（`net11.0`），采用**核心抽象 + 宿主默认实现 + 独立 Runtime 插件库**的结构：

```text
src/core/
├── PeonyAI.Abstractions/       # 抽象层：IAgentRuntime、事件协议、审批、工作区与工具契约
├── PeonyAI/                    # 实现层与本地宿主：MAF 默认 Runtime、SQLite 持久化、Checkpoint、HTTP/SSE API
├── PeonyAI.Codex/              # Codex Runtime 适配器（仅依赖 PeonyAI.Abstractions）
├── PeonyAI.ClaudeCode/         # Claude Code Runtime 适配器（仅依赖 PeonyAI.Abstractions）
├── PeonyAI.GithubCopilot/      # GitHub Copilot CLI Runtime 适配器（仅依赖 PeonyAI.Abstractions）
└── PeonyAI.XXXXX/              # 未来可扩展的其他 Runtime（如 ACP、Gemini CLI、OpenCode 等）
```

### 2.1 依赖规则

1. **单向依赖**：所有 `PeonyAI.<Runtime>` 适配器项目**只能引用 `PeonyAI.Abstractions`**（及自身所需的轻量化协议/进程工具），禁止反向引用 `PeonyAI` 或互相引用。
2. **宿主装配**：`PeonyAI` 引用 `PeonyAI.Abstractions` 和各适配器项目，通过 DI 扩展方法（如 `AddPeonyAICodex()`、`AddPeonyAIClaudeCode()`、`AddPeonyAIGithubCopilot()`）统一注册为 `IEnumerable<IAgentRuntime>`。
3. **MAF 隔离**：`Microsoft.Agents.AI.*` 仅存在于 `PeonyAI` 的内置 Runtime 模块中，不向 `PeonyAI.Abstractions` 或外部 Runtime 适配器泄漏。

## 3. 多 Runtime 架构设计

### 3.1 内置默认 Runtime（MAF）

- 基于 `Microsoft.Agents.AI` + `Microsoft.Extensions.AI` 构建自主 Agent 循环。
- **直连模型提供方**：支持 OpenAI、Anthropic、Azure OpenAI、Ollama 及自定义 OpenAI 兼容端点，无需 LiteLLM 容器。
- **内置知识工作工具集**：
  - 工作区文件工具（列出目录、读文件、写文件、精准修改、全文检索）
  - 办公文档与表格工具（Markdown、CSV、XLSX、DOCX、PDF 解析与生成）
  - 受控脚本执行工具（Python / Node / Shell，带超时与工作目录限制）
  - 联网检索与网页抓取工具
  - MCP 客户端工具桥接与 `SKILL.md`（含受控 `scripts/`）加载器

### 3.2 外部 Runtime 适配机制

每个外部 Runtime 适配器负责三件事：

1. **可用性探测**：检测本机 CLI 可执行文件是否在 `PATH`（或用户自定义路径）中可用，并返回版本与缺失指引。
2. **进程托管与协议转换**：以工作区目录为 `WorkingDirectory` 启动子进程，将各 CLI 的原生输出（如 JSONL / `stream-json` / ACP）实时转换为统一的 `AgentRunEvent` 流。
3. **会话与取消控制**：透传/记录外部 `SessionId` 以支持同一任务多轮追问；收到取消信号或超时时终止整个进程树（`Kill(entireProcessTree: true)`）。

## 4. 本地存储与 Checkpoint 设计

- **SQLite 本地库**：位于用户数据目录（macOS `~/Library/Application Support/PeonyAI/peonyai.db`，Windows `%APPDATA%\PeonyAI\peonyai.db`），开启 WAL 模式支持并发读写。
- **Checkpoint 快照**：
  - 每次任务修改或删除工作区文件前，将原文件内容按哈希备份到 `userData/checkpoints/<taskId>/`，并在 SQLite 记录变更清单（新增 / 修改 / 删除）。
  - 用户点击回滚时，按逆序恢复原文件或删除本次新建文件，保证非 Git 文件夹也能安全撤销。

## 5. 前端与桌面端架构

- **Renderer（React 19 + Vite + TypeScript）**：
  - 专注三栏任务工作台，不再使用后台管理系统外壳。
  - 状态管理使用轻量 Zustand / React Query，事件流通过 SSE 增量更新。
  - 所有固定 UI 文案走集中双语资源（`zh-CN` / `en-US`）。
- **Main + Preload（Electron）**：
  - 保持 `contextIsolation: true`、`nodeIntegration: false`、`sandbox: true`。
  - 仅通过 `contextBridge` 暴露必要的原生能力：系统目录选择、用默认软件打开文件/目录、系统钥匙串读写 API Key、获取本地宿主地址与启动 Token。
  - 托管内嵌 `.NET 11` 可执行文件生命周期：启动时分配随机空闲端口与一次性随机 Token，等待 `/healthz` 就绪后打开窗口；退出时清理子进程。

## 6. 安全边界

1. **本机通信保护**：本地宿主仅绑定 `127.0.0.1` 随机端口，除 `/healthz` 外所有请求均校验 `X-PeonyAI-Token` 请求头，防止本机恶意网页或其他进程调用。
2. **工作区路径隔离**：所有文件工具强制规范化路径（`Path.GetFullPath`）并校验位于绑定工作区根目录内，防止 `..` 路径穿越；跨目录访问必须走审批流。
3. **凭据隔离**：模型 API Key 通过 Electron `safeStorage` 加密存储，不在 SQLite 或明文 JSON 中保存明文密钥。
4. **执行超时与防失控**：所有脚本与外部 CLI 子进程强制设置超时与取消令牌，避免死循环或孤儿进程。

## 7. 客户端打包与分发

- **后端发布**：使用 `dotnet publish src/core/PeonyAI/PeonyAI.csproj -c Release -r <rid> --self-contained true -p:PublishReadyToRun=true`，产出独立可执行目录（不依赖用户预装 .NET 11）。
- **Electron 集成**：通过 `electron-builder` 的 `extraResources` 将对应架构的 `PeonyAI` 发布目录打入安装包资源目录（不打入 `asar`）。
- **目标产物**：
  - macOS：`mac-arm64`（`.dmg` / `.zip`）与 `mac-x64` 分别构建（避免 Universal 合并原生 .NET 二进制冲突）
  - Windows：`win-x64`（NSIS `.exe` 安装包）
- **数据与升级分离**：应用更新仅替换程序本体，用户数据目录中的 SQLite、Checkpoint 与配置保持兼容并自动迁移。
