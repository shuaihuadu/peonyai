# Peony AI

> 单一事实源，遵循 [AGENTS.md 跨工具开放约定](https://agents.md/)；只反映当前状态，不记录变更历史。
>
> `docs/` 下的需求 / 架构 / 详细设计文档是权威依据。文档的 `status:` / `reviewers:` 字段由 Owner 人工确认，AI 不替签。

## 1. 项目定位

Peony AI 是一款跨平台桌面 **AI Agent 应用**（支持 **Windows、Linux、macOS**）。

默认基于 **Microsoft Agent Framework（MAF）** 实现内置 **Peony Agent**，支持用户自定义专属 Agent，并支持通过插件化适配器切换使用 **Codex、Claude Code、GitHub Copilot、Pi Agent、Google Antigravity** 等外部 Agent 运行时（详见 [docs/01-requirements/requirements.md](docs/01-requirements/requirements.md)）。

## 2. 技术栈

- **桌面端**：Electron + React 19 + Vite 6 + TypeScript 5.x + Zustand
- **本地宿主与 Agent 引擎**：.NET 11（`net11.0`）+ ASP.NET Core + Microsoft Agent Framework（`Microsoft.Agents.AI`）+ `Microsoft.Extensions.AI`
- **多模型 Provider**：OpenAI Chat Completion、Claude Messages（Anthropic）、OpenAI Chat Completion 兼容接口（Azure OpenAI、Ollama、DeepSeek 等）
- **本地存储与凭据**：SQLite（`Microsoft.Data.Sqlite`，WAL 模式）；API Key 等敏感凭据仅存操作系统安全存储（Electron `safeStorage`）
- **扩展体系**：多路径本机 Skills（`SKILL.md`）、本机/远程 MCP（`ModelContextProtocol`）、系统内置 Tools 注册框架、定时任务调度器
- **测试**：MSTest.Sdk（后端）、Vitest（前端）、Playwright（端到端）
- **发布目标**：Windows（x64 `.exe`）、Linux（x64 `.AppImage` / `.deb` / `.rpm`）、macOS（arm64 / x64 `.dmg` / `.zip`）

## 3. 模块拓扑与依赖边界

```text
src/
├── app/
│   ├── desktop/                # Electron + React 桌面客户端
│   └── PeonyAI.AppHost/         # Aspire 开发编排（API + Electron，不参与发布）
├── webapi/
│   └── PeonyAI.Api/            # ASP.NET Core 可执行宿主：HTTP/SSE、鉴权与依赖装配
└── core/
    ├── PeonyAI.Abstractions/   # 纯抽象层：IAgentAdapter、统一事件流、审批、内置 Tools、Skills、MCP 契约
    ├── PeonyAI/                # 核心类库：MAF 内置 Peony Agent、模型 Provider、定时调度、持久化装配
    ├── PeonyAI.AgentClientProtocol/  # 共享 Agent Client Protocol 支持
    ├── integrated-agent/       # 外部运行时适配器
    │   ├── PeonyAI.Antigravity/
    │   ├── PeonyAI.ClaudeCode/
    │   ├── PeonyAI.Codex/
    │   ├── PeonyAI.GithubCopilot/
    │   └── PeonyAI.PiAgent/
└── providers/
    └── persistence/            # EF Core 共享仓储与数据库 Provider（通过 PeonyAI 组装工程 PrivateAssets="compile" 隔离）
        ├── PeonyAI.Migrator/   # 一次性数据库迁移与种子入口
        ├── PeonyAI.Persistence.EntityFrameworkCore/
        ├── PeonyAI.Persistence.EntityFrameworkCore.PostgreSql/
        ├── PeonyAI.Persistence.EntityFrameworkCore.Sqlite/
        └── PeonyAI.Persistence.EntityFrameworkCore.SqlServer/
```

### 依赖规则

- **API 与核心隔离**：`PeonyAI.Api` 引用 `PeonyAI` 并装配外部运行时适配器；`PeonyAI` 不反向引用 API 或外部适配器，也不依赖 ASP.NET Core。HTTP 请求 DTO、Controller 与协议兼容响应桥接只放在 API 项目。
- **持久化装配**：`PeonyAI` 的业务服务依赖 `PeonyAI.Abstractions` 中的持久化契约；仅装配代码通过 `UsePersistence()` 按配置选择 SQLite、PostgreSQL 或 SQL Server。核心项目对这三个 Provider 的引用均标记 `PrivateAssets="compile"`，不向宿主传递具体 Provider 的编译引用。
- **单向依赖**：外部运行时适配器（`PeonyAI.Codex`、`PeonyAI.ClaudeCode`、`PeonyAI.GithubCopilot`、`PeonyAI.PiAgent`、`PeonyAI.Antigravity` 等）只能引用 `PeonyAI.Abstractions`，禁止反向引用 `PeonyAI` 或互相引用。
- **MAF 隔离**：`Microsoft.Agents.AI.*` 仅存在于 `PeonyAI` 内置 Agent 模块，不泄漏到 `PeonyAI.Abstractions` 或外部适配器。
- **进程与安全边界**：内嵌本地宿主仅监听 `127.0.0.1` 随机端口并校验 `X-PeonyAI-Token`；Electron 保持 `contextIsolation: true`、`nodeIntegration: false`、`sandbox: true`。
- **原型隔离**：`prototypes/` 仅用于交互与视觉评审，产品代码不得引用 `prototypes/*`。

### 当前范围约束

- 不设计账号登录、注册、找回密码与多用户 RBAC；用户信息保存在本地 SQLite `profiles` 表中，支持多身份切换。
- 桌面端自有 UI 文案支持 `zh-CN` / `en-US` 与浅/深色模式，轻提示统一展示在右下角；界面面向终端用户，避免暴露底层开发术语。
- 系统内置 Tools 保留注册与开关管理框架，具体内置工具按后续迭代逐步开发。

## 4. 文档入口

- 需求说明：[docs/01-requirements/requirements.md](docs/01-requirements/requirements.md)
- 架构设计：[docs/02-architecture/architecture.md](docs/02-architecture/architecture.md)
- 详细设计：[docs/03-detailed-design/detailed-design.md](docs/03-detailed-design/detailed-design.md)
- 实施细则与开发文档：[docs/04-implementation/README.md](docs/04-implementation/README.md)
- 交互原型：[prototypes/peonyai-workbench/README.md](prototypes/peonyai-workbench/README.md)

## 5. 给 AI 工具的通用指令

- **功能实施**：开始开发新功能、实施模块或推进阶段时，使用 [.github/skills/feature-dev/SKILL.md](.github/skills/feature-dev/SKILL.md)，并结合 [karpathy-guidelines](.github/skills/karpathy-guidelines/SKILL.md)。先盘点复用能力并确认范围，实施文档统一放在 `docs/04-implementation/`。
- **Git 工作流**：以 [CONTRIBUTING.md](CONTRIBUTING.md) 为唯一流程事实源。默认分支为 `dev`，日常直接在 `dev` 上开发、验证与推送；`main` 为受保护发布分支，仅通过 `dev -> main` PR 合入，禁止直接在 `main` 上开发或 force push。
- **提交信息**：使用 Conventional Commits 标题；涉及产品代码、测试、架构/详细设计或数据结构变更时，正文包含 `Design / Tests / Verify / Docs / Risk / Task` 六字段（轻量纯文档/配置维护可省略）。
- **签字位**：`docs/` 下文档的 `status:` 与 `reviewers:` 字段一律由人工确认，AI 不替签。
