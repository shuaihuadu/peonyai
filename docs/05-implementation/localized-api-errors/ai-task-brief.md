---
id: localized-rest-problem-details
title: 自有 REST Problem Details 与桌面语言传递
document_type: task-brief
status: draft
authors:
  - name: GitHub Copilot
    role: agent
reviewers: []
created: 2026-12-12
updated: 2026-12-12
---

<!-- markdownlint-disable MD025 -->

# 自有 REST Problem Details · AI 任务简报

## 1. 目标与依据

实现[已确认范围](scope.md)，以空白提示词作为首个 HTTP 验证路径，不改变已有成功响应或协议形状。

## 2. 修改范围

- `PeonyAI.Abstractions` 的共享错误描述符及相关业务结果；`PeonyAI` 中负责产生这些失败的核心服务。
- `PeonyAI.Api` 的错误资源、映射、语言与异常配置，以及现有业务错误返回点。
- 桌面 `src/shared/network/host-client` 与相关测试，`WebApiIntegrationTests` 和必要的双语错误目录测试。
- 更新详细设计的错误响应契约；保留人工确认字段。

## 3. 实施步骤与验证

| 步骤 | 实现要求与位置 | 对应验证 |
| --- | --- | --- |
| 1 | 接入双语资源、错误目录及 Problem Details，先改任务提示词校验 | 发真实 HTTP 请求，检查媒体类型、相同错误码、语言选择和相邻空响应 |
| 2 | 接入其余业务错误和自有 REST 的安全异常边界 | 回归 REST 与流式接口，验证不泄漏内部异常文本 |
| 3 | 桌面共享请求层发送所选语言，并用结构化文案构造错误 | 测试切换语言、结构化错误和空响应回退；执行桌面构建及 lint |

## 4. 验收与交付

执行全解决方案构建、现有 .NET 测试及变更相关桌面测试。需要外部凭据或独立环境的用例如实记录，不改变测试边界。
