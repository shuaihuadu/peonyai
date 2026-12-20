---
id: v1-desktop-completion-record
title: 首期桌面能力补齐实施记录
document_type: implementation-record
status: draft
authors:
  - name: GitHub Copilot
    role: agent
reviewers: []
created: 2026-12-20
updated: 2026-12-20
---

# 首期桌面能力补齐 · 实施记录

## 1. 状态与依据

四项能力已实现，本次新增的聚焦回归均通过。依据为[实施范围](scope.md)及其四份任务简报。变更保留在 `dev` 工作区，无数据库结构变更，未提交、推送或发布。

## 2. 已实现内容

| 子任务 | 实现与边界 |
| --- | --- |
| [任务成果](task-artifacts/ai-task-brief.md) | 从已有任务事件读取成果与文件改动摘要。应用内预览 Markdown、纯文本与 CSV，预览上限 128 KiB、表格上限 100 行。Electron 主进程用任务与成果 ID 向宿主重新校验打开路径，只允许白名单内的文档、媒体与归档文件。 |
| [MCP](mcp/ai-task-brief.md) | 锁定官方 SDK 2.4.1，支持 Stdio、Streamable HTTP 与旧版 SSE。测试连接时显示发现的工具名；内置和自定义智能体的交互调用需逐次批准，仅分析模式和无人值守计划不开放调用。 |
| [计划编辑](schedule-editing/ai-task-brief.md) | 复用新增表单和原保存接口，按原 ID 更新，保留启停状态、运行摘要与非预设频率；取消不写入。 |
| [桌面双语](localization/ai-task-brief.md) | 补齐四个一级页面的界面文字、提示和固定状态，切换时同步文档语言。保存值、用户内容、模型输出和后端消息保持不变。 |

## 3. 验证结果

以下均在 macOS arm64 于 2026-12-20 执行。

| 验证项 | 命令或方式 | 结果 |
| --- | --- | --- |
| Release 构建与 .NET 全量 | `dotnet build PeonyAI.slnx --configuration Release`；`dotnet test --project tests/PeonyAI.Tests/PeonyAI.Tests.csproj --configuration Release` | 构建 0 警告、0 错误；128 项测试通过。 |
| 成果 API | `TaskArtifacts_ReadsOnlyTheRequestedTaskHistoryAsync` | 覆盖任务隔离、空历史、Markdown、带引号 CSV、失效与越界路径、符号链接拒绝及读取上限。 |
| MCP | `McpClientTests` | 4 项通过，涵盖三种传输、协议失败、审批通过/拒绝/取消、SSE 连接关闭与 Stdio 进程退出。无需模型密钥。 |
| 桌面构建、lint、单元测试 | `npm --prefix src/app/desktop run build`；`npm --prefix src/app/desktop run lint -- --ignore-pattern 'resources/local-host/**'`；`npm --prefix src/app/desktop run test` | 构建、源码 lint 和 15 项 Vitest 通过。打包后 lint 排除生成的第三方宿主文件。 |
| 新增 Electron 流程 | `PEONYAI_TEST_REAL_OPEN=1 npm --prefix src/app/desktop run test:e2e -- --grep 'historical task reports\|editing a schedule'` | 2 项通过，覆盖历史成果、差异摘要、macOS 默认应用成功接收文件、编辑计划及新增/立即运行，四页双语与 1080 像素窄窗口浅深色。 |
| Electron 全量 | 先执行 `npm --prefix src/app/desktop run publish:host -- --rid osx-arm64`，再运行完整 Playwright 套件 | 5 项通过，1 项失败；打包宿主迁移启动用例通过。 |

## 4. 缺口与偏差

| 检查 | 实际状态 |
| --- | --- |
| 既有 Markdown 流式布局测试 | 期待在最后一个代码块出现 Mermaid 文本，实际内容仍为 `const pending = 1;`。未修改的 `dev` 基线有相同失败，本次未改动该用例。 |
| Windows、Linux、安装包实机与真实模型调用 | 未执行。MCP 用本地协议服务验证，不等同于实机跨平台或真实模型联调。 |
