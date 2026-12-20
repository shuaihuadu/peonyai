---
id: backend-architecture-alignment
title: 后端架构增量对齐
document_type: scope
status: draft
authors:
  - name: GitHub Copilot
    role: agent
reviewers: []
created: 2026-12-20
updated: 2026-12-20
---

<!-- markdownlint-disable MD025 -->

# 后端架构增量对齐 · 实施范围

## 1. 目标与依据

对齐 [本地宿主设计](../../03-detailed-design/detailed-design.md)下的追踪、接口文档与版本、错误、分页和服务边界。保持未指定版本的桌面端协议和现有数据库兼容性。

## 2. 复用与验收

| 子任务 | 实现边界与复用 | 验收 |
| --- | --- | --- |
| 请求追踪 | API 复用 ASP.NET Core 请求 ID 和 Activity，增加 REST 响应头 | 成功响应带 ID，错误头和正文一致 |
| 接口文档与版本 | API 保留现有路由，仅开发环境提供 OpenAPI，自有 REST 支持显式日期版本 | 旧请求不变，版本和文档入口可验证 |
| REST 错误 | 复用 `ApiProblemDetailsFactory` 和双语资源，仅新版本转换指定的空错误响应 | 同一请求的新旧契约对比，保留语言和错误码 |
| 任务分页 | API、Core 和 EF 复用 `PagedResult` 与分页扩展，新增独立入口 | 旧任务数组不变，分页有界，排序稳定 |
| 服务契约与组装 | 自定义智能体复用领域模型及错误码，Core 接管纯 Core 注册 | 创建和更新共用校验；HTTP 和适配器仍从 API 装配 |

## 3. 不包含

不改数据库迁移、桌面调用、鉴权协议、SSE 和 Anthropic 兼容协议。不为对齐模板引入 Redis、Worker 或多租户。

## 4. 验证门禁

每项先跑对应 HTTP 或服务测试，涉及分页时走真实关系数据库；最后执行 `dotnet build PeonyAI.slnx` 与 `dotnet test --project tests/PeonyAI.Tests/PeonyAI.Tests.csproj`。
