---
id: schedule-run-review
title: 定时任务执行回看
document_type: task-brief
status: draft
authors:
  - name: GitHub Copilot
    role: agent
reviewers: []
created: 2026-12-20
updated: 2026-12-20
---

# 定时任务执行回看 · AI 任务简报

## 1. 目标与依据

定时任务和立即运行的计划都能从执行记录打开完整任务。运行中的列表显示真实执行；执行结束后保留任务关联和现有摘要。依据[实施范围](../scope.md#决策更新定时执行回看与桌面占位操作)和[定时任务需求](../../../01-requirements/requirements.md#35-定时任务)。

## 2. 修改范围

- 核心：`src/core/PeonyAI/Scheduling/`、`src/core/PeonyAI/Tasks/TaskExecutionCoordinator.cs`、`src/core/PeonyAI.Abstractions/Core/Scheduling/`；持久化限 `schedule_runs` 的映射、仓储和三种 Provider 的初始迁移。
- 接入：`SchedulesController`、桌面 `host-client.ts`、`schedules-view.tsx`、现有任务导航和双语资源。复用现有主页任务、成果与文件改动视图。
- 验证：`WebApiIntegrationTests.cs`、`EntityFrameworkRepositoryTests.cs`、已有调度测试及 `settings-workflows.spec.ts`。
- 不改触发器、执行频率、补跑策略、Agent 权限、回复操作或连接器；不增加依赖，不迁移或清理现有开发数据库。

## 3. 实施步骤与验证

| 步骤 | 实现要求 | 对应验证 |
| --- | --- | --- |
| 执行与事件 | `ScheduleExecutor` 复用 `TaskExecutionCoordinator` 的事件持久化和状态更新，等待终态后记录摘要；保留宿主取消传播和计划的无人值守权限 | 集成测试使用受控 Agent，断言实际存储用户消息、正文和成果事件；失败、取消不误记为成功 |
| 状态与关联 | `ScheduleRunRecord` 关联可空任务 ID，持久化使用现有 `schedule_runs`；宿主提供实际活动执行查询，不把「已启用」当作「运行中」 | Agent 被阻塞时可查询活动执行，结束后不再出现；SQLite 重开后历史仍能定位任务，创建任务前失败时仍能看摘要 |
| 桌面回看 | 「运行中」显示实际活动执行；「执行记录」通过任务 ID 打开主页已有任务，链接不存在时仍显示摘要 | Electron 验证活动状态切换、从记录跳转，以及回复、成果、双语文案；计划编辑和启停不回归 |

## 4. 验收与交付

先运行新增的定时执行集成用例和受影响的调度测试，再验证真实 SQLite 关联、桌面流程和构建。PostgreSQL 和 SQL Server 至少检查迁移模型一致性，未连接实库时明确记录。

```shell
dotnet test --project tests/PeonyAI.Tests/PeonyAI.Tests.csproj --filter 'FullyQualifiedName~WebApiIntegrationTests|FullyQualifiedName~EntityFrameworkRepositoryTests'
dotnet build PeonyAI.slnx
npm --prefix src/app/desktop run build
npm --prefix src/app/desktop run lint -- --ignore-pattern 'resources/local-host/**'
npm exec --prefix src/app/desktop -- playwright test -c src/app/desktop settings-workflows.spec.ts
```

## 5. 边界

- 先交付定时回看，回复操作和原生连接器另行确认行为和范围。沿用全新开发库策略，不补回此前未保存的对话与成果。
