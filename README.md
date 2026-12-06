# Peony AI

English | [简体中文](README.zh-CN.md)

> [!WARNING]
> Peony AI is under active development and has not reached a stable release. Features, configuration, local storage schemas, and internal APIs may introduce breaking changes.

Peony AI is a **local-first, zero-Docker, single-installer desktop agent workbench** for everyday knowledge work—drafting documents, analyzing spreadsheets, running scripts, and conducting research directly on your local folders.

Built with **Electron + React + .NET 11 + [Microsoft Agent Framework](https://github.com/microsoft/agent-framework)**, Peony AI comes with the built-in **Peony** agent out of the box and supports pluggable switching to **Claude Code**, **Codex**, **GitHub Copilot**, and custom agents you design.

## Features

- **Zero-Docker, install and run**: Single desktop installer with an embedded self-contained .NET 11 local host and SQLite storage—no Docker, external database, or login server required.
- **Folder-bound tasks & safe undo**: Bind any local folder, reference files directly, review changes in a side drawer, and restore original files with one click even outside Git repositories.
- **Built-in & pluggable agents**: Use the built-in **Peony** agent (Microsoft Agent Framework), design your own custom agents in the Agent Studio, or switch seamlessly to locally installed **Claude Code**, **Codex**, and **GitHub Copilot**.
- **Human-in-the-loop control**: Choose between advice-only, ask-before-editing, and automatic modes, with inline confirmation cards before risky edits or script runs.
- **Skills, tools & MCP**: Load `SKILL.md` skills from multiple local directories, toggle built-in office/web tools, and connect local (Stdio) or remote (HTTP/SSE) MCP servers.
- **Scheduled tasks**: Run recurring workflows (weekly reports, competitor briefs, reconciliation checks) on a schedule with full run history.
- **Bilingual & themeable**: Supports `zh-CN` / `en-US` and light / dark themes.

## Architecture & Project Layout

```text
src/
├── app/desktop/                # Electron + React 19 + Vite + TypeScript desktop workbench
└── core/
    ├── PeonyAI.Abstractions/   # Core contracts (IAgentAdapter, events, approvals, skills, MCP)
    ├── PeonyAI/                # .NET 11 local host, built-in Peony (MAF), SQLite, scheduler
    ├── PeonyAI.Codex/          # Codex adapter (planned)
    ├── PeonyAI.ClaudeCode/     # Claude Code adapter (planned)
    └── PeonyAI.GithubCopilot/  # GitHub Copilot adapter (planned)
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

- ✅ Requirements, architecture, detailed design, and interactive UI prototype
- ✅ .NET 11 local host foundation & Electron desktop shell cleanup
- 🚧 Multi-project abstraction layer (`PeonyAI.Abstractions`) & SQLite local store
- 🚧 Built-in **Peony** agent (MAF), office document tools, approvals, and one-click file restore
- 🚧 Full desktop workbench UI integration (Home, Skills & Tools, Scheduled Tasks, Settings)
- 🚧 External agent adapters (`Codex`, `Claude Code`, `GitHub Copilot`), MCP client, and scheduler
- 🚧 Single-installer packaging for macOS (arm64/x64) and Windows (x64)

## Follow the WeChat Official Account

Interested in the engineering behind AI agents, Microsoft Agent Framework, and .NET AI development? Scan the QR code to follow “全栈哥” for project updates, architecture notes, and practical write-ups.

![全栈哥 WeChat official account QR code](src/app/desktop/public/quanzhange.jpg)

## License

[MIT License](LICENSE)
