# Peony AI

English | [简体中文](README.zh-CN.md)

> [!WARNING]
> Peony AI is under active development and has not reached a stable release. Features, configuration, local storage schemas, and internal APIs may introduce breaking changes.

Peony AI is a cross-platform desktop **AI Agent application** for **Windows, Linux, and macOS**.

Built with **Electron + React + .NET 11 + [Microsoft Agent Framework](https://github.com/microsoft/agent-framework)**, Peony AI ships with the built-in **Peony Agent** by default and supports custom agents as well as pluggable external agent runtimes including **Codex**, **Claude Code**, **GitHub Copilot**, **Pi Agent**, and **Google Antigravity**.

## Features

- **Cross-platform desktop app**: Native installers for **Windows, Linux, and macOS** with local storage and no account login required (user profile is saved locally).
- **Built-in Peony Agent & custom agents**: Powered by **Microsoft Agent Framework (MAF)** by default, with a visual Agent Studio to create and customize your own agents.
- **Pluggable agent runtimes**: Switch seamlessly across **Peony Agent**, **Codex**, **Claude Code**, **GitHub Copilot**, **Pi Agent**, **Google Antigravity**, and future adapters.
- **Multi-provider models**: Connect **OpenAI Chat Completion**, **Claude Messages (Anthropic)**, and **OpenAI Chat Completion–compatible** endpoints (such as Azure OpenAI, Ollama, DeepSeek, etc.).
- **Local Skills, MCP & built-in Tools**: Load `SKILL.md` skills from multiple local directories, connect local (Stdio) or remote (HTTP/SSE) MCP servers, and toggle built-in system tools.
- **Scheduled tasks**: Run recurring tasks on a schedule with full execution history.
- **Folder tasks & safe undo**: Work directly on local folders with human-in-the-loop confirmations, result previews, and one-click file restore.
- **Bilingual & themeable**: Supports `zh-CN` / `en-US` and light / dark themes.

## Architecture & Project Layout

```text
src/
├── app/desktop/                # Electron + React 19 + Vite + TypeScript desktop app
├── webapi/
│   └── PeonyAI.Api/            # ASP.NET Core executable host: HTTP/SSE, authentication, dependency composition
└── core/
    ├── PeonyAI.Abstractions/   # Core contracts (IAgentAdapter, events, approvals, tools, skills, MCP)
    ├── PeonyAI/                # Core library: built-in Peony Agent (MAF), model providers, SQLite, scheduler
    ├── PeonyAI.Codex/          # Codex runtime adapter (planned)
    ├── PeonyAI.ClaudeCode/     # Claude Code runtime adapter (planned)
    ├── PeonyAI.GithubCopilot/  # GitHub Copilot runtime adapter (planned)
    ├── PeonyAI.PiAgent/        # Pi Agent runtime adapter (planned)
    └── PeonyAI.Antigravity/    # Google Antigravity runtime adapter (planned)
```

For full specifications, see:
- [Requirements](docs/01-requirements/requirements.md)
- [Architecture](docs/03-architecture/architecture.md)
- [Detailed Design](docs/04-detailed-design/detailed-design.md)
- [Interactive UI Prototype](prototypes/peonyai-workbench/README.md)

## Technology

- **Desktop**: Electron · React 19 · Vite · TypeScript
- **Local Host & Agent Engine**: .NET 11 · ASP.NET Core · Microsoft Agent Framework · Microsoft.Extensions.AI
- **Local Storage & Office Tools**: SQLite (`Microsoft.Data.Sqlite`) · ClosedXML · OpenXML · PdfPig
- **Extensibility**: Multi-path Skills (`SKILL.md`) · Model Context Protocol (MCP) · Pluggable CLI/SDK adapters
- **Testing**: MSTest · Vitest · Playwright

## Local Development

Before contributing, please read the [development and branch workflow](CONTRIBUTING.md).

Install the [.NET 11 SDK](global.json) and Node.js (with npm), then clone and build:

```bash
git clone https://github.com/shuaihuadu/peonyai.git
cd peonyai

# Build .NET 11 backend
dotnet build PeonyAI.slnx

# Install & build Electron desktop client
npm --prefix src/app/desktop ci
npm --prefix src/app/desktop run build
```

### Preview the Interactive Prototype

```bash
python3 -m http.server 6800 --directory prototypes/peonyai-workbench
```

Then open <http://localhost:6800/> in your browser.

## Roadmap

- ✅ Requirements, arc Agent** (MAF), multi-provider models (OpenAI Chat Completion / Claude Messages / compatible), built-in tools, approvals, and one-click file restore
- 🚧 Full desktop app UI integration (Home, Skills & Tools, Scheduled Tasks, Settings)
- 🚧 External agent runtime adapters (`Codex`, `Claude Code`, `GitHub Copilot`, `Pi Agent`, `Google Antigravity`), MCP client, and scheduler
- 🚧 Cross-platform packaging for Windows (x64), Linux (x64), and macOS (arm64/ls, and one-click file restore
- 🚧 Full desktop workbench UI integration (Home, Skills & Tools, Scheduled Tasks, Settings)
- 🚧 External agent adapters (`Codex`, `Claude Code`, `GitHub Copilot`), MCP client, and scheduler
- 🚧 Single-installer packaging for macOS (arm64/x64) and Windows (x64)

## Follow the WeChat Official Account

Interested in the engineering behind AI agents, Microsoft Agent Framework, and .NET AI development? Scan the QR code to follow “全栈哥” for project updates, architecture notes, and practical write-ups.

![全栈哥 WeChat official account QR code](src/app/desktop/public/quanzhange.jpg)

## License

[MIT License](LICENSE)
