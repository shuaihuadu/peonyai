---
id: IMPL-GLOBAL-NOTICES
title: 桌面全局提示条实施范围
document_type: scope
status: draft
authors:
  - name: GitHub Copilot
    role: agent
reviewers: []
created: 2026-12-21
updated: 2026-12-21
---

# 桌面全局提示条 · 实施范围

## 1. 目标与依据

- 让用户在首页、技能和工具、定时任务、设置中都能看到需要关注的应用级信息。提示条位于一级导航右侧、主内容区顶部，不随页面滚动。
- 依据本次确认的顶部提示条方案，以及[架构设计](../../02-architecture/architecture.md)和[详细设计](../../03-detailed-design/detailed-design.md)的桌面布局约定。原有右下角轻提示继续处理操作反馈。

## 2. 当前基线与复用

| 路径 / 符号 | 当前能力 | 复用或调整方式 |
| --- | --- | --- |
| [app.tsx](../../../src/app/desktop/src/app.tsx)、[app.css](../../../src/app/desktop/src/styles/app.css) | 一级导航和各页面共用的根布局 | 在右侧主内容区顶部渲染一次提示条，保留页面现有的滚动容器。 |
| [app-store.ts](../../../src/app/desktop/src/stores/app-store.ts) | Zustand 全局状态和短时轻提示 | 保留 `showToast`，另用全局提示状态承接有标识、时长、关闭策略和操作的消息。 |
| [host-client.ts](../../../src/app/desktop/src/shared/network/host-client.ts) | 已有 `hostClient.health()`，通过 Electron 连接信息访问后台 | 使用一个应用级健康查询判断断连和恢复；保留原本的连接和鉴权路径。 |
| [home-view.tsx](../../../src/app/desktop/src/views/home-view.tsx)、[resources.ts](../../../src/app/desktop/src/shared/i18n/resources.ts) | 首页用任务或文件夹请求失败推断断连，有现成双语文案 | 替换首页局部提示，将文案移至全局提示区域；单次业务请求失败不判定为断连。 |
| [AppHost](../../../src/app/PeonyAI.AppHost/Program.cs) | 已将同一端点传给 API 和 Electron | 仅覆盖端口配置，保留端点引用和启动顺序。 |
| [Electron 主进程](../../../src/app/desktop/electron/main.ts)、[API 启动入口](../../../src/webapi/PeonyAI.Api/Program.cs) | 已负责启动迁移器和 API、退出清理及本机鉴权 | API 绑定后通过子进程输出报告实际端点；窗口先打开，通过 IPC 获取状态、重试和查看诊断。 |

## 3. 范围

- 提示按标识更新，支持定时消失、持续显示、可选手动关闭和操作按钮。首个实际来源是本地服务连接状态；同一展示能力可由后续重要公告复用。
- 断连提示提供「重试」，不重复堆叠；连接恢复后自动移除。区分启动中、启动失败、运行中断连和缺少桌面桥接；「设置 → 后端服务」只读展示连接状态，「检测连接」仅检查状态，不重启服务。
- 开发端默认 Vite `19800`、AppHost API `19900`；用 `PeonyAI__ApiPort` 覆盖 AppHost 的 API 端口。发布版由 Kestrel 直接绑定 `127.0.0.1:0`，主进程与依赖本机 API 的智能体均使用实际地址。保留回环绑定、启动 Token 和 Electron 权限设置。
- 不接入公告后台，不做持久通知中心、手填服务地址或远程宿主接入，不改变 HTTP 接口契约、数据库结构或旧数据。

## 4. 完成条件

- 断连提示不可手动关闭，直到健康检查恢复；其他提示的关闭策略和时长由发布方指定。浏览器预览缺少桌面连接能力时，提示引导到桌面窗口。
- 按[任务简报](notice-bar/ai-task-brief.md)验证端口覆盖、发布版就绪与重试、提示跨页和关闭策略、双语和窄窗口，并用真实桌面连接验证「每 2 天」定时任务保存回显。
