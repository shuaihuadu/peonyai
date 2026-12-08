# Peony AI

[English](README.md) | 简体中文

> [!WARNING]
> Peony AI 当前处于活跃开发阶段，尚未发布稳定版本。功能、配置、本地数据结构与内部接口都可能发生 Breaking Change。

Peony AI 是一款跨平台桌面 **AI Agent 应用**，支持 **Windows、Linux 与 macOS**。

基于 **Electron + React + .NET 11 + [Microsoft Agent Framework](https://github.com/microsoft/agent-framework)** 构建，默认内置 **Peony Agent**，支持自定义专属 Agent，并可按需切换使用 **Codex、Claude Code、GitHub Copilot、Pi Agent、Google Antigravity** 等多种外部 Agent 运行时。

## 核心能力

- **跨平台桌面应用**：支持 **Windows、Linux、macOS**，无需登录账号即可使用，用户信息保存在本地并支持多身份切换。
- **默认内置 Peony Agent 与自定义 Agent**：默认采用 **Microsoft Agent Framework（MAF）** 实现 **Peony Agent**，并提供双栏设计工坊定制专属 Agent。
- **多 Agent 运行时支持**：支持切换 **Peony Agent**、**Codex**、**Claude Code**、**GitHub Copilot**、**Pi Agent**、**Google Antigravity** 等多种运行时。
- **多模型 Provider 接入**：支持 **OpenAI Chat Completion**、**Claude Messages（Anthropic）** 以及 **OpenAI Chat Completion 兼容接口**（如 Azure OpenAI、Ollama、DeepSeek 等）。
- **本机 Skills、MCP 与系统内置 Tools**：支持多路径加载本机 `SKILL.md` 技能、接入本地（Stdio）或远程（HTTP/SSE）MCP 服务，并保留可扩展的系统内置 Tools。
- **定时任务**：支持按计划自动执行重复任务并保留历史执行记录。
- **文件夹协作与安全恢复**：直接围绕本机文件夹执行任务，支持协作模式选择、操作确认、成果预览与一键恢复原文件。
- **双语与深浅主题**：支持简体中文（`zh-CN`）与英文（`en-US`），支持浅色与深色模式。

## 架构与目录结构

```text
src/
├── app/desktop/                # Electron + React 19 + Vite + TypeScript 桌面端
├── webapi/
│   └── PeonyAI.Api/            # ASP.NET Core 可执行宿主：HTTP/SSE、鉴权与依赖装配
└── core/
    ├── PeonyAI.Abstractions/   # 核心抽象层（IAgentAdapter、事件流、审批、内置 Tools、Skills、MCP）
    ├── PeonyAI/                # 核心类库：内置 Peony Agent (MAF)、模型 Provider、SQLite、定时调度
    ├── PeonyAI.Codex/          # Codex 运行时适配器（规划中）
    ├── PeonyAI.ClaudeCode/     # Claude Code 运行时适配器（规划中）
    ├── PeonyAI.GithubCopilot/  # GitHub Copilot 运行时适配器（规划中）
    ├── PeonyAI.PiAgent/        # Pi Agent 运行时适配器（规划中）
    └── PeonyAI.Antigravity/    # Google Antigravity 运行时适配器（规划中）
```

详细文档：
- [需求说明](docs/01-requirements/requirements.md)
- [架构设计](docs/03-architecture/architecture.md)
- [详细设计](docs/04-detailed-design/detailed-design.md)
- [交互原型说明](prototypes/peonyai-workbench/README.md)

## 技术栈

- **桌面端**：Electron · React 19 · Vite · TypeScript
- **本地宿主与智能体引擎**：.NET 11 · ASP.NET Core · Microsoft Agent Framework · Microsoft.Extensions.AI
- **本地存储与办公文档**：SQLite（`Microsoft.Data.Sqlite`）· ClosedXML · OpenXML · PdfPig
- **扩展体系**：多路径 Skills（`SKILL.md`）· Model Context Protocol（MCP）· 可插拔外部智能体适配器
- **测试**：MSTest · Vitest · Playwright

## 本地开发

开始贡献代码前，请先阅读 [开发与分支工作流](CONTRIBUTING.md)。

本机需安装 [.NET 11 SDK](global.json) 与 Node.js（含 npm），克隆后直接构建：

```bash
git clone https://github.com/shuaihuadu/peonyai.git
cd peonyai

# 构建 .NET 11 本地宿主
dotnet build PeonyAI.slnx

# 安装依赖并构建 Electron 桌面端
npm --prefix src/app/desktop ci
npm --prefix src/app/desktop run build
```

### 预览交互原型

```bash
python3 -m http.server 6800 --directory prototypes/peonyai-workbench
```

浏览器打开 <http://localhost:6800/> 即可体验完整交互原型。

## Roadmap

- ✅ 需求说明、架构设计、详 Agent**（MAF）、多模型 Provider（OpenAI Chat Completion / Claude Messages / 兼容接口）、系统内置 Tools、确认审批与一键恢复原文件
- 🚧 桌面端全量界面接入（主页、技能和工具、定时任务、设置）
- 🚧 外部 Agent 运行时适配器（`Codex`、`Claude Code`、`GitHub Copilot`、`Pi Agent`、`Google Antigravity`）、MCP 客户端与定时任务调度器
- 🚧 Windows（x64）、Linux（x64）与 macOS（arm64/x64）三平台一键恢复原文件
- 🚧 新版桌面工作台全量接入（主页、技能和工具、定时任务、设置）
- 🚧 外部智能体适配器（`Codex`、`Claude Code`、`GitHub Copilot`）、MCP 客户端与定时任务调度器
- 🚧 macOS（arm64/x64）与 Windows（x64）单安装包打包分发

## 关注公众号

如果你也关注 AI Agent 的工程化落地、Microsoft Agent Framework 与 .NET AI 开发，欢迎扫码关注「全栈哥」。项目进展、架构思考和实践记录会持续分享。

![全栈哥公众号二维码](src/app/desktop/public/quanzhange.jpg)

## 许可证

[MIT License](LICENSE)
