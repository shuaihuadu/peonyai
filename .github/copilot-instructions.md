# GitHub Copilot Instructions

## 沟通

- 使用简体中文。解释逻辑或实现时，先用一两句话直接回答，再按需说明什么情况下发生、系统做什么、结果是什么。优先用日常表达，必要的字段名、方法名和协议名保留原样，并简短解释其含义。
- 涉及容易混淆的概念、权限或状态时，说明它们的区别，以及允许、拒绝、未传参数、返回空值或失败分别意味着什么，只讲与问题相关的分支。以当前代码或已确认的设计为依据，区分已实现行为、设计意图和待确认事项。

## 项目与协作

- Peony AI 是基于 Microsoft Agent Framework 的智能体工作空间。技术栈、模块边界、依赖白名单和 v1 禁区以 [AGENTS.md](../AGENTS.md) 为准。
- 指代产品时，在界面、正文和代码注释中写作 `Peony AI`，在解决方案、项目和代码标识符中写作 `PeonyAI`；GitHub 和包名等小写标识使用 `peonyai`。已持久化的兼容标识不随品牌名自动替换。
- 同一工作区里的 Agent Framework、Kernel Memory 等依赖源码可用于核对 API、示例和行为，不作为 Peony AI 的编码风格来源。直接复用外部源码前，核查具体文件或组件的许可证和声明保留要求，不用仓库根许可证推定所有组件的许可。
- 明确的任务直接执行；需求或设计取舍不明确时，说明影响和可行选项，再请 Owner 决定。发现问题或更合适的方案时直接说明理由；决定明确后按约定执行。

## Git 与验证

- 执行 Git 操作前读 [CONTRIBUTING.md](../CONTRIBUTING.md)。默认分支为 `dev`，日常开发可直接在 `dev` 上进行；禁止在受保护的 `main` 分支上直接开发或 push，发布时通过 PR 将 `dev` 合入 `main`。
- 未经用户明确要求，不提交、不推送、不创建或合并 PR；不绕过分支保护或检查。
- 运行与变更范围匹配的验证，说明实际结果与未验证事项。不要顺手修改无关代码或测试。

## 编码与跨平台

- 文本文件使用 UTF-8 无 BOM，行尾和缩进遵循 [.editorconfig](../.editorconfig)。
- 脚本和文档示例优先使用仓库已有的跨平台工具（如 `dotnet`、`npm`）。代码拼接文件系统路径时使用 `Path.Combine`、`path.join` 等平台 API，不硬编码分隔符或个人机器的绝对路径。

## 按路径加载的规则

| 规则 | 适用文件 | 内容 |
| --- | --- | --- |
| [C#](instructions/csharp.instructions.md) | `**/*.cs` | 后端分层、C# 风格、EF Core 和构建 |
| [.NET 测试](instructions/dotnet-testing.instructions.md) | `tests/**/*.cs`、`tests/**/*.csproj` | MSTest、行为验证、失败测试的修复边界 |
| [桌面端](instructions/desktop.instructions.md) | `src/app/desktop/**/*` | Electron 进程边界、UI、本地化和 npm |

## 文档

- 开发新功能、实施模块或推进阶段时使用 [feature-dev](skills/feature-dev/SKILL.md)，编码全程结合 [karpathy-guidelines](skills/karpathy-guidelines/SKILL.md)。先读 [实施细则](../docs/04-implementation/README.md)，确认复用清单、待决边界与实施文档后再编码。
- 实施范围、任务简报和实施记录统一放在 `docs/04-implementation/<feature-name>/`，复用 [已有模板](../docs/_templates/implementation-scope.template.md)与已有功能文档，不重复新建同一功能的实施材料。
- 项目文档使用简体中文 Markdown，架构、拓扑和流程图使用 Mermaid。过程性说明追加到现有阶段文档的「决策更新」，不另建临时文档。
- 不为每次小改动写总结；确需新建总结文档时先征得用户确认。正式设计与评审状态由 Owner 确认，不代签、不替改人工确认字段。
