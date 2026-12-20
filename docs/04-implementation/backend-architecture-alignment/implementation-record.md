---
id: backend-architecture-alignment
title: 后端架构增量对齐
document_type: implementation-record
status: draft
authors:
  - name: GitHub Copilot
    role: agent
reviewers: []
created: 2026-12-20
updated: 2026-12-20
---

<!-- markdownlint-disable MD025 -->

# 后端架构增量对齐 · 实施记录

## 1. 状态与依据

已实现[实施范围](scope.md)的五项优化。未改桌面端、数据库结构及历史迁移；HTTP 调用约定已回写[详细设计](../../03-detailed-design/detailed-design.md#4-本地-http--sse-api-契约)。

## 2. 已实现内容

- 自有 REST 复用 `HttpContext.TraceIdentifier` 和 `Activity` 写入关联头；日期版本及其 OpenAPI 文档不包含 SSE 和 Anthropic 兼容协议。
- 开发环境提供受宿主令牌保护的 OpenAPI。日期版本使用原路由，统一指定的空错误响应；无版本请求保留空响应约定。
- 任务沿用现有分页结果和 EF 查询扩展；新入口不改变原列表形状。
- 自定义智能体创建与更新均在 `AgentService` 校验名称，保持成功响应字段。纯核心服务移回 `PeonyAIBuilderExtensions` 装配，原 API 注册入口保留，HTTP 桥接与外部适配器仍由 API 注册。

## 3. 验证结果

| 验证项 | 命令或测试 | 结果 |
| --- | --- | --- |
| 真实 HTTP | `WebApiIntegrationTests` | 23 项通过，覆盖追踪、OpenAPI、错误版本、分页和自定义智能体验证 |
| 完整构建 | `dotnet build PeonyAI.slnx --configuration Release` | 通过 |
| 后端回归 | `dotnet test --project tests/PeonyAI.Tests/PeonyAI.Tests.csproj --configuration Release --no-build` | 123 项通过，0 失败，0 跳过 |

分页使用真实 SQLite 验证；PostgreSQL 和 SQL Server Provider 已编译，未分别连接数据库验证分页。
