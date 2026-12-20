---
id: v1-mcp
title: MCP 工具发现与执行
document_type: task-brief
status: draft
reviewers: []
---

# MCP 工具发现与执行 · AI 任务简报

依据：[实施范围](../scope.md)。允许修改 `Directory.Packages.props`、Core 项目引用、`McpClientManager`、`McpService`、内置 Agent 工具装配、MCP API 及桌面 MCP 页和相关测试。新增依赖仅限架构已明确的 `ModelContextProtocol`；实施时按对应 API 和目标框架核实并锁定版本。

| 步骤 | 实现与验证 |
| --- | --- |
| 连接与发现 | 官方客户端统一探测与发现，保留现有配置；用本地测试服务覆盖 Stdio、Streamable HTTP、SSE 和协议错误，界面显示发现的工具名。 |
| 执行与回收 | 将已启用服务发现的工具提供给内置 Agent；验证拒绝和取消不执行、允许后返回工具结果，以及结束后连接和子进程回收。 |

首个聚焦检查为 `PeonyAI.Tests` 中新增的 MCP 行为测试，只需要本地测试服务和已有 .NET SDK，不依赖真实模型密钥。
