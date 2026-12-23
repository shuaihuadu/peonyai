---
id: architecture-peonyai-desktop-agent
title: Peony AI · 架构设计
document_type: architecture
status: draft
authors:
  - name: GitHub Copilot
    role: agent
reviewers: []
created: 2026-12-05
updated: 2026-12-14
---

<!-- markdownlint-disable MD025 -->

# Peony AI · 架构设计

> 本文档定义 Peony AI 桌面 Agent 应用的总体架构、客户端双进程模型、.NET 11 多项目拓扑、多 Agent 运行时与模型 Provider 接入架构、Skills/MCP/内置 Tools/定时调度设计以及三平台打包分发方案。`status` 与 `reviewers` 由 Owner 人工确认，AI 不代签。

依据：[需求说明](../01-requirements/requirements.md)。实现契约见[详细设计](../03-detailed-design/detailed-design.md)。

## 1. 总体架构

Peony AI 是跨平台桌面 Agent 应用（Windows / Linux / macOS），采用 **Electron 桌面前端 + 内嵌 .NET 11 自包含宿主（Sidecar）** 的双进程架构：所有 Agent 编排循环、工具执行、文件备份、Skills 加载、MCP 客户端、定时调度与 SQLite 持久化都在本机宿主运行，大模型推理按用户配置的 Provider 调用云端或本机兼容接口。

```mermaid
flowchart TB
    subgraph Desktop["Electron 桌面端 (src/app/desktop)"]
        Renderer["React 19 + Vite + TypeScript<br/>固定图标栏 / 主页 / 技能和工具 / 定时任务 / 设置"]
        Preload["Preload (contextBridge)"]
        Main["Electron Main<br/>窗口 / 原生目录选择 / safeStorage 密钥 / shell.openPath / Sidecar 生命周期"]
        Renderer <--> Preload <--> Main
    end

    subgraph Host[".NET 11 内嵌宿主 (PeonyAI.Api + PeonyAI)"]
      Api["PeonyAI.Api: 本地 HTTP + SSE 服务<br/>127.0.0.1 随机端口 + 启动 Token"]
      Orchestrator["PeonyAI 核心类库<br/>任务编排 / 审批代理 / FileGuard 备份 / 定时调度 / Skill 扫描 / MCP 客户端 / 内置 Tools"]
        Store["SQLite (peonyai.db, WAL) + 本地文件备份"]
        Models["模型 Provider 层<br/>Chat Completions / Responses / Messages / Gemini<br/>独立端点规则与认证策略"]
        Abs["PeonyAI.Abstractions<br/>IAgentAdapter / AgentRunEvent / IApprovalBroker / IBuiltInTool"]
        Maf["默认内置 Peony Agent + 自定义 Agent<br/>Microsoft Agent Framework (MAF)"]
    end

    subgraph Runtimes["可插拔外部 Agent 运行时适配器"]
        Codex["PeonyAI.Codex"]
        Claude["PeonyAI.ClaudeCode"]
        Copilot["PeonyAI.GithubCopilot"]
        Pi["PeonyAI.PiAgent"]
        Antigravity["PeonyAI.Antigravity"]
        Future["PeonyAI.XXXXX"]
    end

    Renderer -->|HTTP REST + SSE| Api
    Main -.->|spawn / healthz / kill| Api
    Api --> Orchestrator
    Orchestrator --> Store
    Orchestrator --> Abs
    Abs -.-> Maf
    Maf --> Models
    Abs -.-> Codex & Claude & Copilot & Pi & Antigravity & Future
```

## 2. 后端项目拓扑（.NET 11）

后端统一使用 `.NET 11`（`net11.0`），采用**核心抽象层 + 核心服务类库 + API 可执行宿主 + 独立外部运行时适配器库**的分层结构：

```text
src/core/
├── PeonyAI.Abstractions/       # 纯抽象层：IAgentAdapter、统一事件流、审批、内置 Tools/Skills/MCP 契约
├── PeonyAI/                    # 核心服务类库：MAF Peony Agent、模型 Provider、自定义 Agent、定时调度、持久化装配
├── PeonyAI.AgentClientProtocol/  # 共享 Agent Client Protocol 支持
└── integrated-agent/           # 外部运行时适配器
    ├── PeonyAI.Antigravity/
    ├── PeonyAI.ClaudeCode/
    ├── PeonyAI.Codex/
    ├── PeonyAI.GithubCopilot/
    └── PeonyAI.PiAgent/

src/providers/persistence/      # EF Core 共享仓储与数据库 Provider
├── PeonyAI.Migrator/           # 一次性数据库迁移与种子入口
├── PeonyAI.Persistence.EntityFrameworkCore/
├── PeonyAI.Persistence.EntityFrameworkCore.PostgreSql/
├── PeonyAI.Persistence.EntityFrameworkCore.Sqlite/
└── PeonyAI.Persistence.EntityFrameworkCore.SqlServer/

src/webapi/
└── PeonyAI.Api/                # API 可执行宿主：Controller、请求 DTO、鉴权、HTTP/SSE 与依赖装配
```

### 2.1 依赖规则

1. **单向依赖**：所有 `PeonyAI.<Runtime>` 适配器项目**只能引用 `PeonyAI.Abstractions`** 及自身所需的轻量化协议/进程工具，禁止反向引用 `PeonyAI` 或互相引用。
2. **宿主装配**：`PeonyAI.Api` 引用核心服务与外部适配器，通过 DI 扩展方法（如 `AddPeonyAICodex()`、`AddPeonyAIClaudeCode()`、`AddPeonyAIGithubCopilot()`、`AddPeonyAIPiAgent()`、`AddPeonyAIAntigravity()`）统一注册为 `IEnumerable<IAgentAdapter>`。`PeonyAI` 不引用 API、外部适配器或 ASP.NET Core；HTTP 兼容桥接留在 API 层。
3. **MAF 隔离**：`Microsoft.Agents.AI.*` 仅存在于 `PeonyAI` 内置 Agent 模块中，不向 `PeonyAI.Abstractions` 或外部运行时适配器泄漏。
4. **持久化装配**：核心业务服务依赖 `PeonyAI.Abstractions` 中的持久化契约。`PeonyAI` 的 `UsePersistence()` 按配置选择 SQLite（默认）、PostgreSQL 或 SQL Server，并调用相应的内部注册方法。核心项目以 `PrivateAssets="compile"` 引用这三个 Provider，不向宿主传递具体 Provider 的编译引用。

## 3. 核心子系统架构

### 3.1 内置 Peony Agent 与自定义 Agent（MAF）

- 默认使用 **Microsoft Agent Framework（MAF）** + `Microsoft.Extensions.AI` 构建 **Peony Agent**。
- 用户在「设置 → 智能体」中创建的自定义 Agent（名称、简介、配色、模型、指令与启用技能）同样由 MAF 动态装配为 `AIAgent` 实例。

### 3.2 多模型 Provider 接入层

基于 `Microsoft.Extensions.AI.IChatClient` 统一屏蔽协议差异，以两组独立策略组合客户端：

- **API 格式策略**：`OpenAIChatCompletions`、`OpenAIResponses`、`AnthropicMessages`、`GeminiGenerateContent`，分别复用 OpenAI、Anthropic 与 Google 官方 SDK 的 `AsIChatClient`；支持消息、流式与工具调用，不按模型名称分派。
- **端点规则**：`Custom`、`OpenAI`、`Anthropic`、`Google`、`Azure`，决定地址、路径和支持组合。OpenAI 可选择 Chat Completions 或 Responses；Azure 可选择这两种格式或 Anthropic Messages，不提供 Azure Gemini。自定义服务须实际兼容所选协议，不能由厂商或模型名推断。
- **认证策略**：`None`、`ApiKey`、`AzureCli`、`ClientSecret`、`DefaultAzureCredential`，独立获取凭据并逐请求、逐重试应用认证。无认证仅允许自定义非 Gemini 服务，不以伪密钥代替；其他厂商签名需按明确规范另行接入。
- **装配与职责**：现有 DI 显式注册协议、认证策略，`ModelConnectionResolver` 解析连接，`ChatClientFactory` 选择协议并返回由调用者释放的客户端。重复注册、未知策略及非法组合明确失败，不静默回退。`ModelProviderService` 负责连接测试与错误脱敏；SDK 相关策略契约留在核心层。

配置分别保存 `ApiFormat`、`EndpointType`、`AuthenticationMethod`、`DefaultModel` 与 `BaseUrl`。Azure 使用 HTTPS 资源根地址与部署名称，OpenAI 格式使用 `/openai/v1/`，Messages 使用 `/anthropic/v1/messages`；是否支持某模型由实际部署决定。旧模型配置通过增量 EF 迁移明确转换，保留 ID、地址、模型与认证；不能无损表示的新配置会阻止回滚，不重置用户库或安全存储键。

Azure CLI 复用用户已完成的 `az login`，Peony AI 不代登录、不修改默认订阅；Entra ID 客户端密钥使用租户 ID、客户端 ID 与密钥值（不是密钥 ID）。桌面端新建 Azure 配置时默认选中 `DefaultAzureCredential`，由 SDK 按宿主环境选择可用身份，仅允许 Azure 公有云官方资源域名，不接收应用内的身份字段或密钥。已有配置不自动切换。Entra 身份须具备相应 Azure OpenAI 数据面权限，例如 `Cognitive Services OpenAI User`。认证方式及适用的身份字段可持久化；API Key 与客户端密钥值仅在 Electron 安全存储中加密持久化，在宿主中仅保留进程内副本。安全存储不可用时拒绝保存秘密，不降级为明文或 Base64。

### 3.3 外部 Agent 运行时适配机制

每个外部运行时适配器实现统一的 `IAgentAdapter` 接口，负责：

1. **本机可用性探测**：检测 CLI/本地运行时是否已安装，返回版本号或安装提示；未安装时在前端置灰，不影响内置 `Peony Agent` 使用。
2. **协议桥接与事件映射**：以目标文件夹为工作目录启动或连接运行时，将各自原生协议（如 Codex `app-server` JSON-RPC / `exec --json`、Claude Code `stream-json`、Copilot CLI/SDK、Pi Agent / Antigravity 协议）实时转换为统一的 `AgentRunEvent` 流。
  原生会话续接要求上一次绑定的目录与本轮一致。切换目录时，宿主不传旧会话标识，仅用已保存的用户文字和原始回复接续；旧目录的附件与原生工具状态不随请求传递。
3. **会话续跑与进程树回收**：记录外部 `ExternalSessionId` 支持多轮追问；取消、超时或退出时回收整个进程树（`Kill(entireProcessTree: true)`）。

### 3.4 系统内置 Tools、本机 Skills 与本机 MCP

- **系统内置 Tools**：通过统一的 `IBuiltInToolProvider` / `AIFunction` 注册机制保留并管理系统内置工具（具体工具列表可按业务需求演进，如文件夹读写与搜索、办公文档/表格处理、受控脚本执行、联网检索等），每个内置工具均可独立启停并受协作模式与审批策略约束。
- **本机 Skills**：支持配置多个本地 Skill 目录（默认 `~/.peonyai/skills`，可新增如 `~/.agents/skills` 或任意本机路径），扫描解析 `SKILL.md` 并按需注入 Agent 上下文。
- **本机 MCP**：集成官方 .NET MCP Client（`ModelContextProtocol`），支持 **本地进程（Stdio）** 与 **远程地址（Streamable HTTP / SSE）**，发现的 MCP 工具自动包装为 `AIFunction` 供 Agent 调用。

### 3.5 定时任务调度引擎

- `PeonyAI.Api` 宿主注册并运行核心类库中的 `BackgroundService`（`ScheduleRunnerService`），按计划周期触发目标 Agent 与文件夹任务。到点执行和立即运行共享任务事件记录；`schedule_runs` 保存结果摘要和用于回看正文、步骤与成果的可空任务 ID。活动执行由当前宿主提供，不从计划启用状态或历史记录推断。

## 4. 本地数据存储与用户信息（无登录）

- **本地 SQLite（`Microsoft.Data.Sqlite` + WAL）**：存放在各平台标准用户数据目录：
  - macOS：`~/Library/Application Support/PeonyAI/peonyai.db`
  - Windows：`%APPDATA%\PeonyAI\peonyai.db`
  - Linux：`${XDG_CONFIG_HOME:-~/.config}/PeonyAI/peonyai.db`
- **本地用户信息**：不设计登录与账号鉴权；用户信息（称呼、角色、沟通偏好、背景与多身份切换）保存在本地 `profiles` 表中，并在执行任务时注入 Agent 上下文。
- **文件安全与一键恢复（`FileGuardService`）**：修改或删除目标文件夹文件前自动按内容哈希备份到 `userData/checkpoints/<taskId>/`，支持单文件与整任务一键恢复。

## 5. 前端与桌面端架构

- **Renderer（React 19 + Vite + TypeScript + Zustand）**：
  - 最左侧固定 `60px` 一级图标栏（主页 / 技能和工具 / 定时任务 / 设置 + 底部语言切换 / 主题切换 / 头像）。
  - 技能和工具、定时任务、设置均采用「左侧二级菜单 + 右侧全页内容区」布局；轻提示统一在右下角展示。
  - 所有固定 UI 文案走集中双语资源（`zh-CN` / `en-US`）。
- **Main + Preload（Electron）**：
  - 保持 `contextIsolation: true`、`nodeIntegration: false`、`sandbox: true`。
  - 暴露原生目录选择、`shell.openPath`、系统钥匙串（`safeStorage`）读写密钥，并托管内嵌 `.NET 11` 宿主生命周期。

## 6. 安全边界

1. **本机通信保护**：发布版内嵌宿主仅绑定 `127.0.0.1`，端口由系统在实际绑定时分配；Aspire 开发宿主使用可配置的回环端口。除 `/health` 外所有请求均校验 `X-PeonyAI-Token`。
2. **目录边界控制**：文件工具按执行开始时确认的文件夹校验 `Path.GetFullPath`，越界操作必须审批。一轮中途改变会话的目录选择，不会更改该轮的工具目录，也不把已有批准带到新目录。无文件夹的消息走 Peony 的模型文本流，不注册本机工具、Skills 或 MCP，不启动脚本或外部 Agent 进程，也不借用默认目录。历史成果与文件恢复按记录归属访问，不使用会话的新选择。
3. **凭据隔离**：模型 API Key 与外部连接密钥仅经 Electron `safeStorage`（macOS Keychain / Windows DPAPI / Linux libsecret）加密保存，不落明文配置。
4. **子进程可控**：所有脚本、MCP 进程与外部运行时子进程强制配置超时与取消回收，避免僵尸进程。

## 7. 三平台打包与分发（Windows / Linux / macOS）

- **后端自包含发布**：使用 `dotnet publish src/webapi/PeonyAI.Api/PeonyAI.Api.csproj -c Release -r <rid> --self-contained true -p:PublishSingleFile=true` 生成各平台可执行文件（Windows 为 `PeonyAI.Api.exe`，Linux/macOS 为 `PeonyAI.Api`），核心类库和 .NET 运行时随宿主发布，无需单独安装 .NET。宿主启用全球化以支持双语错误资源；Linux 仍需系统提供兼容的 ICU 库。
- **Electron 集成**：通过 `electron-builder` 的 `extraResources` 将对应平台发布产物打入安装包：
  - **Windows**：`win-x64`（NSIS `.exe` 安装包）
  - **macOS**：`osx-arm64`、`osx-x64`（`.dmg` / `.zip` 分别构建）
  - **Linux**：`linux-x64`（`.AppImage` / `.deb` / `.rpm`）
- **数据与升级分离**：应用升级不覆盖用户数据目录中的 SQLite 数据库、用户信息与文件备份。
