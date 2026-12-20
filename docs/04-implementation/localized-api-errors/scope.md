---
id: localized-api-errors
title: 本地 REST 错误码与多语言
document_type: scope
status: draft
authors:
  - name: GitHub Copilot
    role: agent
reviewers: []
created: 2026-12-12
updated: 2026-12-12
---

<!-- markdownlint-disable MD025 -->

# 本地 REST 错误码与多语言 · 实施范围

## 1. 目标与依据

- **目标**：Peony AI 自有 REST API 使用 RFC 9457 Problem Details，业务错误码不随语言变化，标题和说明支持简体中文与英文。
- **依据**：[详细设计的本地宿主边界](../../03-detailed-design/detailed-design.md)及已确认的错误机制标准对齐范围。

## 2. 当前基线与复用

| 路径 / 符号                     | 当前能力                                     | 复用或调整方式                                               |
| ------------------------------- | -------------------------------------------- | ------------------------------------------------------------ |
| `PeonyAI.Api` MVC Controller    | 业务失败返回 `{ error }`，绑定失败保留空响应 | 在宿主统一映射业务错误，不开启 MVC 的空响应改写              |
| 核心服务与结果类型              | 产生业务失败原因                             | 保留业务判断；在拥有该判断的位置为需要区分的失败分配错误码   |
| 桌面 `app-store`、`host-client` | 已有双语选择和共享 JSON 请求入口             | 显式发送所选语言，读取 Problem Details，不重复翻译服务端正文 |
| `WebApiIntegrationTests`        | 通过真实 HTTP 覆盖业务错误与空响应边界       | 复用测试宿主，新增双语与稳定错误码断言                       |

- **确需新增**：错误描述符与目录、双语 `.resx`、请求语言选择及统一 Problem Details 映射。

## 3. 范围

- **包含**：自有 REST 原有业务错误 JSON、意外异常的安全响应，以及桌面端同步适配；默认 `zh-CN`，支持 `en-US`。
- **不包含**：路由、成功响应、空 `400` / `404` / `415`、鉴权、SSE 和 Anthropic 兼容协议；不改持久化或第三方运行时错误。

## 4. 完成条件

- 同一失败在不同语言下返回相同 HTTP 状态和 `code`、不同 `title` 和 `detail`；不回显意外异常内部信息。
- 桌面语言切换后，下一次 JSON 请求使用新语言；原有空响应与流式协议回归通过。

## 5. 决策更新

- 日期版本对空 `400` / `404` / `415` 的扩展由[后端架构增量对齐](../backend-architecture-alignment/scope.md)实施；未指定版本仍遵循上述边界。
