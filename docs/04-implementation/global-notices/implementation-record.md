---
id: IMPL-GLOBAL-NOTICES-RECORD
title: 桌面全局提示条与本地服务实施记录
document_type: implementation-record
status: draft
authors:
  - name: GitHub Copilot
    role: agent
reviewers: []
created: 2026-12-21
updated: 2026-12-21
---

# 桌面全局提示条与本地服务 · 实施记录

## 1. 状态与依据

已按[实施范围](scope.md)实现。发布版启动路径已用本机 macOS arm64 自包含后台与真实 Electron 验证；Aspire 联合启动和其他平台仍有验证缺口。

## 2. 已实现内容

| 路径 | 职责 |
| --- | --- |
| [AppHost](../../../src/app/PeonyAI.AppHost/Program.cs) | 默认 `19900`，通过 `PeonyAI__ApiPort` 覆盖；两端复用同一个回环端点引用。 |
| [API 启动](../../../src/webapi/PeonyAI.Api/Program.cs)、[Electron 主进程](../../../src/app/desktop/electron/main.ts) | Kestrel 直接绑定回环随机端口，通过子进程输出报告地址；窗口不等待后台，重试不重复启动，退出释放连接。 |
| [桌面布局](../../../src/app/desktop/src/app.tsx)、[本地服务状态](../../../src/app/desktop/src/shared/network/use-local-service.ts) | 全局提示支持更新、限时、关闭和操作；断连提示跨页面保留，恢复后重新同步密钥并刷新数据。设置显示只读状态和有限诊断。 |

## 3. 验证结果

| 验证项 | 实际结果 |
| --- | --- |
| AppHost Release 构建 | `dotnet build` 通过。 |
| Web API 集成测试 | `WebApiIntegrationTests` 25 项通过；用新就绪消息发现监听端口。 |
| 桌面构建、lint、Vitest | 构建与 lint 通过；18 项单测通过，含更新端口与令牌、停止请求和提示计时。 |
| Electron 与 SQLite | 模型设置与定时任务工作流共 5 项通过。含占用默认端口、迁移失败重试、宿主退出恢复、跨页提示和真实「每 2 天」保存回显。单独复验业务 `500` 不触发离线提示，通过。 |
| Edge 浏览器预览 | 540px 下中英提示可见，无未捕获页面错误，不请求本地 API。 |

## 4. 未验证事项

- 未取得完整 Aspire 联合启动回执。旧预览也占用 Vite `19800`；不使用现有开发数据库做测试迁移。
- 未验证 Windows、Linux 和 macOS x64 安装包；macOS arm64 验证使用真实嵌入二进制和 Electron，未签发安装包。
