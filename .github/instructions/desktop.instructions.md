---
description: "编写、修改或评审 PeonyAI 桌面端时使用：覆盖 Electron IPC、React、npm 和双语 UI。"
applyTo: "src/app/desktop/**/*"
---

# 桌面端规范

- 桌面端是 Electron + React + Vite + TypeScript 应用，不是纯浏览器 SPA。样式与组件体系遵循 Tailwind CSS + shadcn/ui 风格（Markdown 渲染使用 `streamdown`）；文件名使用 kebab-case。包管理器使用 npm，维护现有 `package-lock.json`，不要改用其他包管理器。
- `electron/` 下的主进程负责窗口管理、系统托盘、原生菜单、自动更新、文件系统访问与跨锁屏连接保活（见 [ADR-011](../../docs/03-architecture/adr/ADR-011-auto-lock-with-inflight-task-survival.md)）。React 渲染进程运行在 Chromium 沙箱，不直接访问 Node.js 或文件系统，也不模拟这些原生能力。
- 主进程和渲染进程通过 IPC 通信，由 preload 通过 `contextBridge` 暴露所需接口。禁止关闭 `contextIsolation` 或开启 `nodeIntegration`。
- 功能模块使用 `src/shared/network/` 调用后端，不绕过共享网络层；不要在本地缓存对话历史。
- 固定 UI 文案放入 [resources.ts](../../src/app/desktop/src/shared/i18n/resources.ts)，同步维护 `zh-CN` 和 `en-US`。跨页面操作优先复用 `common.*`；不翻译后端错误正文、模型输出、用户数据、Agent 内容或 ASR 内容。
