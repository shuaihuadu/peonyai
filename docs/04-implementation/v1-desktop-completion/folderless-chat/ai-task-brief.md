---
id: v1-desktop-folderless-chat
title: 无文件夹对话
document_type: task-brief
status: draft
authors:
  - name: GitHub Copilot
    role: agent
reviewers: []
created: 2026-12-22
updated: 2026-12-22
---

# 无文件夹对话 · AI 任务简报

## 1. 目标与依据

- **目标**：未添加或未选择文件夹时，用户可直接用 Peony Agent 或应用内自定义 Agent 发送文本并继续追问，刷新或重启后仍可打开历史、重新生成和赞踩。只有显式选择目录才创建工作区任务。
- **依据**：[范围与复用清单](../scope.md#拟议决策无文件夹对话)、[任务与目录设计](../../../03-detailed-design/detailed-design.md)、[进程及目录边界](../../../02-architecture/architecture.md)。

## 2. 修改范围

- **核心与契约**：`src/core/PeonyAI.Abstractions/Core/Tasks/`、`Core/Operations/`，以及 `src/core/PeonyAI/Services/TaskService.cs`、`Tasks/TaskExecutionCoordinator.cs`、`Agents/PeonyAgentAdapter.cs`。在启动文件工具之前区分运行路径；不把空值传入外部适配器共有的 `AgentRunRequest`。
- **持久化**：`src/providers/persistence/PeonyAI.Persistence.EntityFrameworkCore/` 的任务实体、映射和仓储；SQLite、PostgreSQL 和 SQL Server 的 `Migrations/` 与快照。使用 `dotnet ef migrations add` 生成，不改初始迁移。
- **宿主**：`src/webapi/PeonyAI.Api/Controllers/TasksController.cs`、任务创建请求、API 错误资源；保留现有鉴权、URL 和流式协议。
- **桌面**：`src/app/desktop/src/views/home-view.tsx` 及相邻工作区选择组件、`src/app/desktop/src/shared/network/`、`src/app/desktop/src/shared/i18n/`；复用当前输入框、目录选择和回复工具栏。
- **测试与文档**：`tests/PeonyAI.Tests/` 的任务、关系持久化和 Web API 测试，`src/app/desktop/tests/agent-composer.spec.ts` 及同一任务流程的现有回归；实现后更新现有需求、架构、详细设计及实施记录中的相关段落。
- **不做与禁止修改**：不改外部适配器、定时任务契约、Electron 进程权限或凭据存储，不增加依赖，不自动绑定现有目录，不伪造空工作区或 ID。
- **编码前必读**：[项目总指令](../../../../AGENTS.md)、[Copilot 规则](../../../../.github/copilot-instructions.md)、[karpathy-guidelines](../../../../.github/skills/karpathy-guidelines/SKILL.md)、[C# 规范](../../../../.github/instructions/csharp.instructions.md)、[.NET 测试规范](../../../../.github/instructions/dotnet-testing.instructions.md)、[桌面规范](../../../../.github/instructions/desktop.instructions.md)。新增变更路径前补读适用规则并更新范围。

## 3. 实施步骤与验证

| 步骤 | 实现要求 | 验证 |
| --- | --- | --- |
| 任务归属 | `folderId` 缺失或 `null` 代表不绑定；传入无效或不存在的目录 ID 不降级为普通聊天。任务的目录外键改为可空，已有绑定及删除行为不变，不改事件表和计划关联。 | 首个检查用临时 SQLite 和受控模型：空目录列表时创建成功，显式未知 ID 被拒绝。接着在三种 Provider 验证增量迁移保留既有任务与事件、新记录可空、非空外键仍生效。不能无损降级时拒绝降级，不删、不重绑普通对话。 |
| 无工具运行 | 宿主独立校验 Agent、模式和附件，拒绝无目录的外部 Agent 和文件相关请求。只发送用户正文、原始回复历史和该 Agent 的文本指令；不向模型注册文件、终端、Skills、MCP 或其他本机工具，不启动外部进程。续用现有任务状态、SSE、取消、重新生成和赞踩。 | 审查受控模型请求，确认无目录、附件、工具，后续请求保留原始历史、不含备选与反馈。验证取消、错误、重连、对话重开和旧工作区行为；工作区专用接口不读取或修改任何目录。 |
| 桌面 | 新对话默认无文件夹，同一输入框可直接发送；用户可显式选已有目录或添加目录。从现有工作区任务进入时保持原绑定，不给已有普通对话加权限。无目录时不提供引用本地文件、成果和改动入口；界面中英双语。 | Electron 覆盖首次启动零目录、普通聊天和追问、重开历史，有存量目录也不自动继承，以及显式选目录创建任务。验证外部 Agent 仍要求选目录、旧任务仍可继续对话。 |

## 4. 验收与交付

- 先新增无目录创建的 HTTP 测试并运行最窄检查；再覆盖普通对话追问、迁移和 Electron。数据库验证使用独立测试库，不修改当前开发版或安装版的用户数据。
- 不使用真实云端模型凭据。PostgreSQL 和 SQL Server 以对应数据库为准，不用 SQLite 结果代替。

```shell
dotnet test --project tests/PeonyAI.Tests/PeonyAI.Tests.csproj --filter "FullyQualifiedName~FolderlessChat"
dotnet build PeonyAI.slnx --configuration Release
npm --prefix src/app/desktop run lint -- --ignore-pattern 'resources/local-host/**'
npm --prefix src/app/desktop run test
npm --prefix src/app/desktop run test:e2e -- agent-composer.spec.ts --grep "folderless chat"
```

实施后更新[桌面实施记录](../implementation-record.md)，注明实际验证和环境缺口。

## 5. 风险与待确认项

- 首版提议不支持在已有普通对话里绑定项目；后续需要操作项目时，从选定目录发起新任务。Codex 无项目的工作目录与读写边界另行验证，不在本任务放开。
- 本次会升级任务表；旧数据原样保留。新增无文件夹任务后，旧版本不能识别这种记录，不做向下兼容转换。
