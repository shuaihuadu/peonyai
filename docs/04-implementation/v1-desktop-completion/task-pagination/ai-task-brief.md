---
id: v1-desktop-task-pagination
title: 桌面任务分页
document_type: task-brief
status: draft
authors:
  - name: GitHub Copilot
    role: agent
reviewers: []
created: 2026-12-21
updated: 2026-12-21
---

<!-- markdownlint-disable MD025 -->

# 桌面任务分页 · AI 任务简报

> Owner 已确认开始实施本简报范围。

## 1. 目标与依据

- 主页侧栏每次只请求一页任务，翻页不切换正在查看的对话。定时执行记录仍能跳转到不在当前页的任务。
- 复用清单见[实施范围](../scope.md#拟议决策桌面任务分页)。接口约定见[详细设计](../../../03-detailed-design/detailed-design.md#L353)。

## 2. 修改范围

- 桌面端的 `src/shared/network/host-client.ts`、`src/views/home-view.tsx`、`src/views/schedules-view.tsx`、`src/shared/i18n/resources.ts`，以及分页控件所需的 `src/styles/app.css`。
- 优先复用 `tests/desktop-layout.spec.ts` 和 `tests/settings-workflows.spec.ts`；其余已有 Electron 测试仅同步受影响的 HTTP 测试数据与断言。
- 不改后端、数据库、任务排序、文件访问权限、事件协议、宿主认证或 Electron 进程配置；不增加依赖、搜索和页大小设置，不兼容不支持分页的旧版宿主。
- **编码前必读**：动手前阅读[项目职责与依赖边界](../../../../AGENTS.md)、[项目总指令](../../../../.github/copilot-instructions.md)、[karpathy-guidelines](../../../../.github/skills/karpathy-guidelines/SKILL.md)和[桌面端规范](../../../../.github/instructions/desktop.instructions.md)。新增变更路径时，先补读其匹配的全部规范并更新本项，再编辑。

## 3. 实施步骤与验证

| 步骤 | 实现要求 | 对应验证 |
| --- | --- | --- |
| 1 | 在 `host-client.ts` 复用现有请求、认证和错误处理，接入分页及单任务接口。主页沿用现有查询机制按页加载列表，按选中 ID 独立加载任务；不新增对话历史的本地持久化。 | 检查页面不直接发起 HTTP 请求。Electron 放入 21 条任务，断言第一页以 `pageSize=20` 请求，下一页出现第 21 条，且不访问全量列表接口。 |
| 2 | 在现有侧栏加入分页控件，沿用现有按钮样式和主题变量；固定文案在 `resources.ts` 同步维护 `zh-CN` 和 `en-US`。翻页保留当前对话；新建成功回到第一页并打开新任务。 | 验证首尾按钮状态、翻页保留对话、新建后列表及选中项刷新、两种语言的分页文案；检查浅深色、常规和窄窗口布局以及页面异常。 |
| 3 | 定时记录按 ID 查询和打开任务，保留任务不存在的提示。 | 复用定时回看用例，分页结果不包含目标任务，仍可看到完整对话及成果；不存在的任务不跳转。 |

## 4. 验收与交付

```shell
npm --prefix src/app/desktop run test:e2e -- --grep 'task history pagination|schedule activity shows actual runs'
npm --prefix src/app/desktop run build
npm --prefix src/app/desktop run lint -- --ignore-pattern 'resources/local-host/**'
npm --prefix src/app/desktop run test
```

确认现有 Electron 全量用例中依赖任务列表的路径没有退回旧接口。完成后更新已有[实施记录](../implementation-record.md)，报告实际执行的命令和结果。

## 5. 已确认边界

- 固定每页 20 条，使用上一页、下一页；翻页时保留当前对话。
- 已有任务照常读取，不迁移或重写数据。桌面端与支持分页的宿主配套交付，不加入旧接口回退。
