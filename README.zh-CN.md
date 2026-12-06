# Peony AI

[English](README.md) | 简体中文

> [!WARNING]
> Peony AI 当前处于活跃开发阶段，尚未发布稳定版本。功能、配置、本地数据结构与内部接口都可能发生 Breaking Change。

Peony AI 是一款**本地桌面优先、零 Docker 依赖、安装即用**的通用知识工作智能体工作台，面向文档起草、表格分析、自动化脚本与信息调研，直接围绕你的本地文件夹协作。

基于 **Electron + React + .NET 11 + [Microsoft Agent Framework](https://github.com/microsoft/agent-framework)** 构建，默认内置 **Peony** 智能体，并支持可插拔切换 **Claude Code**、**Codex**、**GitHub Copilot** 以及你自行设计的专属智能体。

## 核心能力

- **零 Docker，单包安装即用**：桌面安装包内嵌自包含 `.NET 11` 本地宿主与 SQLite 存储，无需安装 Docker、外部数据库或登录服务器。
- **文件夹协作与一键恢复**：选择任意本地文件夹并直接引用文件，右侧按需预览成果文档、表格与改动差异，非 Git 目录也能一键恢复原文件。
- **内置 + 自定义 + 可插拔外部智能体**：默认内置 **Peony**（Microsoft Agent Framework），支持在双栏设计工坊中定制专属智能体，也可随时切换本机已安装的 **Claude Code**、**Codex** 与 **GitHub Copilot**。
- **可控的人机协作**：支持「仅分析建议 / 修改前询问 / 直接代办」三种模式，涉及高风险修改或脚本执行时弹出内联确认卡片。
- **多路径 Skills、常用工具与 MCP**：支持配置多个本地 Skill 目录加载 `SKILL.md`、开关内置办公/联网工具，以及接入本地（Stdio）或远程（HTTP/SSE）MCP 服务。
- **定时任务自动化**：按日、工作日、周或月自动执行周报汇总、竞品简报、对账提醒等重复任务，并保留完整执行记录。
- **双语与深浅主题**：支持简体中文（`zh-CN`）与英文（`en-US`），支持浅色与深色模式。

## 架构与目录结构

```text
src/
├── app/desktop/                # Electron + React 19 + Vite + TypeScript 桌面工作台
└── core/
    ├── PeonyAI.Abstractions/   # 核心抽象层（IAgentAdapter、事件流、审批、Skills、MCP）
    ├── PeonyAI/                # .NET 11 本地宿主、内置 Peony (MAF)、SQLite、定时调度
    ├── PeonyAI.Codex/          # Codex 适配器（规划中）
    ├── PeonyAI.ClaudeCode/     # Claude Code 适配器（规划中）
    └── PeonyAI.GithubCopilot/  # GitHub Copilot 适配器（规划中）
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

- ✅ 需求说明、架构设计、详细设计与完整交互原型
- ✅ .NET 11 本地宿主基础骨架与 Electron 桌面端精简
- 🚧 多项目抽象层（`PeonyAI.Abstractions`）与 SQLite 本地数据层
- 🚧 内置 **Peony** 智能体（MAF）、办公文档工具、确认审批与一键恢复原文件
- 🚧 新版桌面工作台全量接入（主页、技能和工具、定时任务、设置）
- 🚧 外部智能体适配器（`Codex`、`Claude Code`、`GitHub Copilot`）、MCP 客户端与定时任务调度器
- 🚧 macOS（arm64/x64）与 Windows（x64）单安装包打包分发

## 关注公众号

如果你也关注 AI Agent 的工程化落地、Microsoft Agent Framework 与 .NET AI 开发，欢迎扫码关注「全栈哥」。项目进展、架构思考和实践记录会持续分享。

![全栈哥公众号二维码](src/app/desktop/public/quanzhange.jpg)

## 许可证

[MIT License](LICENSE)
