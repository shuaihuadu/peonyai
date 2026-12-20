---
id: v1-artifacts
title: 任务成果预览与打开
document_type: task-brief
status: draft
reviewers: []
---

# 任务成果预览与打开 · AI 任务简报

依据：[实施范围](../scope.md)。允许修改 Core 的 `Services/TaskService.cs` 及所需成果读取类型、API 的 `TasksController.cs` 及响应类型、桌面主页、共享网络层、i18n、对应 Electron IPC 和相关测试。不修改 Provider、数据结构或 Agent 事件格式。

| 步骤 | 实现与验证 |
| --- | --- |
| 查询 | 用现有任务事件返回成果。先扩展 `WebApiIntegrationTests`：保存过的成果可从任务读取，没有事件时为空。 |
| 预览与打开 | 用工作区校验和有限读取实现预览，在主页展示文件与已有差异摘要。覆盖失效文件、越界路径拒绝、任务重开以及真实 Electron 打开默认应用。 |

首个聚焦检查：`dotnet test --project tests/PeonyAI.Tests/PeonyAI.Tests.csproj --filter-class '*WebApiIntegrationTests'`。桌面阶段追加相关 Playwright 用例。
