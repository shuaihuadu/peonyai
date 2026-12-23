---
id: v1-desktop-conversation-management
title: 对话列表管理
document_type: task-brief
status: draft
authors:
  - name: GitHub Copilot
    role: agent
reviewers: []
created: 2026-12-24
updated: 2026-12-24
---

<!-- markdownlint-disable MD025 -->

# 对话列表管理 · AI 任务简报

## 1. 目标与依据

- 在主页侧栏管理单条对话：非空标题可保存，置顶可取消，最后置顶的在最前，删除前须确认。
- 依据：[实施范围与复用清单](../scope.md#决策更新对话列表管理)、[任务 API 和主页交互设计](../../../03-detailed-design/detailed-design.md)。沿用[桌面任务分页](../task-pagination/ai-task-brief.md)，不把排序放到桌面当前页里。

## 2. 修改范围

- 后端：`src/core/PeonyAI.Abstractions/Core/Tasks/` 下的 `ITaskRepository.cs`、`TaskRecord.cs`，`PeonyErrors.cs`，`src/core/PeonyAI/Services/TaskService.cs` 及确有必要的同任务互斥路径；`src/webapi/PeonyAI.Api/Controllers/TasksController.cs`、对应请求类型和两种语言的错误资源。
- 持久化：共享 Entity、配置和 `TaskRepository`，SQLite、PostgreSQL 和 SQL Server 的对应迁移与模型快照。
- 桌面：`host-client.ts`、`home-view.tsx`、对话行和操作弹窗、`resources.ts` 及相关样式。优先复用 `EntityFrameworkRepositoryTests.cs`、`WebApiIntegrationTests.cs` 及 `desktop-layout.spec.ts` 内的侧栏分页测试约定。
- 不改外部 Agent 会话、工作目录文件、定时计划及已有执行记录。不引入新依赖、回收站或批量操作。不改宿主认证、Electron 安全设置及 SSE 协议。
- **编码前必读**：[项目职责与依赖边界](../../../../AGENTS.md)、[项目总指令](../../../../.github/copilot-instructions.md)、[karpathy-guidelines](../../../../.github/skills/karpathy-guidelines/SKILL.md)、[C# 规范](../../../../.github/instructions/csharp.instructions.md)、[.NET 测试规范](../../../../.github/instructions/dotnet-testing.instructions.md)和[桌面端规范](../../../../.github/instructions/desktop.instructions.md)。新增变化路径前先核对适用规则，并补充本节。

## 3. 实施步骤与验证

| 步骤 | 实现要求 | 对应验证 |
| --- | --- | --- |
| 1 | EF Core 在任务主记录保存可空置顶顺序，通过 `dotnet ef` 为三个 Provider 生成迁移。连续置顶在持久化层获得严格递增顺序，并发置顶不产生相同顺序。列表和分页先按置顶顺序倒序，再保留原活动时间与 ID 排序。 | 实际关系数据库放入跨页任务，验证先置顶 A 再置顶 B 得到 B、A；验证并发、取消置顶、重开后持久性和旧库升级后数据仍可读。 |
| 2 | `TaskService` 校验手工标题修剪后为 1 至 120 个 UTF-16 代码单元，不修改标题列或存量标题。按 ID 修改标题或显式设置置顶状态。删除只允许已停止的会话，并与同任务的启动、重新生成、恢复文件等操作互斥；API 复用现有错误格式。删除不访问工作目录或外部运行时。 | API 验证空白标题、未知 ID、运行中拒绝删除，校验真正删除和现有关联约束；断言工作目录文件、其他对话及定时执行记录不变。 |
| 3 | 对话行菜单支持键盘操作、置顶/取消置顶、重命名和确认删除。置顶后回到第一页并保留当前查看项。删除当前会话回到新建对话；删除其他会话保留当前选中项，最后一页清空时回到可用页。失败时保留原数据并显示错误。 | Electron 覆盖跨页置顶、取消置顶、改名、取消删除、删除成功和失败；检查选中状态、双语、主题和窄窗口菜单布局。 |

## 4. 验收与交付

- 先跑新增的仓储或 API 聚焦用例，再跑相关 .NET 构建和回归；使用临时数据库检查迁移。SQLite 是桌面默认库，PostgreSQL 和 SQL Server 以各自数据库验证，不以 SQLite 代替结果。
- 桌面先构建，再运行 `desktop-layout.spec.ts` 中的相关 Electron 用例、桌面 lint 和必要单测；不调用真实模型或使用用户数据库。
- 完成后同步需求与详细设计，在[现有实施记录](../implementation-record.md)记载实际结果、限制和未验收项。

## 5. 已确认边界

- 删除本地对话不可撤销。保留工作目录文件、备份文件、外部原生会话和定时执行记录；删除前明确告知用户无法再从该对话预览成果或恢复文件。运行中不自动停止，由用户停止后再删除。
