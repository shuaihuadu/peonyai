---
id: IMPL-GLOBAL-NOTICES-BAR
title: 桌面全局提示条任务简报
document_type: task-brief
status: draft
authors:
  - name: GitHub Copilot
    role: agent
reviewers: []
created: 2026-12-21
updated: 2026-12-21
---

# 桌面全局提示条 · AI 任务简报

## 1. 目标与依据

在不会随导航卸载的应用布局里展示全局消息，首个场景为后台断连。复用能力与非目标见[实施范围](../scope.md)。

## 2. 修改范围

- 桌面端 `src/app/desktop/src/` 下的 `app.tsx`、`stores/app-store.ts`、`styles/app.css`、`shared/i18n/resources.ts`、`shared/network/host-client.ts`、`views/home-view.tsx`，及必要的提示条组件和同目录测试。
- 配置与启动涉及 AppHost `Program.cs`、API `Program.cs`、核心 `HostRuntimeEndpoint` 与其直接消费者，以及桌面端 `electron/main.ts`、`electron/preload.ts` 和桥接声明；只读状态复用设置页。
- Electron 行为验证优先复用 `src/app/desktop/tests/settings-workflows.spec.ts`。不改 Electron 权限、HTTP 接口契约或存储，也不增加依赖。

## 3. 实施步骤与验证

| 步骤 | 实现要求 | 对应验证 |
| --- | --- | --- |
| 前置 | AppHost 读取端口配置；发布版 API 直接绑定回环随机端口，成功后报告就绪。Electron 窗口独立于子进程启动，失败时允许单次重试并提供不含凭据的诊断。 | 占用 `19900` 后验证开发覆盖及发布版自动绑定；确认实际端点、鉴权、失败清理和恢复。 |
| 1 | 实现带标识、可选显示时长、关闭策略和动作的提示状态；根布局负责渲染，关闭按钮可键盘访问。 | 状态测试覆盖超时关闭、持续显示、手动关闭和同标识更新。 |
| 2 | 在根布局运行统一的 `/health` 检查，支持超时、定期复查和手动重试；首次检查期间不报断连，恢复后移除对应提示。移除首页重复提示。 | Electron 模拟健康检查失败及恢复，验证跨页只出现同一条提示、重试可用、普通业务请求失败不出现全局断连。 |
| 3 | 验证提示条在浅深色和双语下不挤压导航或覆盖页面；验证通用动作可触发跳转。 | 在窄窗口断言提示与内容不重叠，验证关闭和操作按钮的键盘可达性。 |

## 4. 验收

运行提示状态的 Vitest、定向 Electron 工作流、桌面构建和 lint。验证后记录实际结果，未确认和未验证事项不标为完成。
