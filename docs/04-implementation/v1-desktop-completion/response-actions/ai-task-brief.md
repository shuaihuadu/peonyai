---
id: v1-desktop-response-actions
title: 主页回复操作
document_type: task-brief
status: draft
authors:
  - name: GitHub Copilot
    role: agent
reviewers: []
created: 2026-12-22
updated: 2026-12-22
---

# 主页回复操作 · AI 任务简报

## 1. 目标与依据

- **目标**：主页同一问题下可生成独立的文本备选回复；每条已完成的文本回复可点赞、点踩或清除反馈，重启后保留。
- **依据**：[回复操作范围与复用清单](../scope.md#决策更新回复操作)、[架构设计](../../../02-architecture/architecture.md)、[本地 HTTP 与 SSE 契约](../../../03-detailed-design/detailed-design.md#4-本地-http--sse-api-契约)。

## 2. 修改范围

- **核心与契约**：`src/core/PeonyAI/Services/TaskService.cs`、`src/core/PeonyAI/Tasks/`、`src/core/PeonyAI/Agents/PeonyAgentAdapter.cs`、`src/core/PeonyAI.Abstractions/Core/Tasks/` 和 `src/core/PeonyAI.Abstractions/Core/Operations/`。在任务域定义生成标记和反馈载荷，复用现有事件表；只在内置 Agent 上添加无工具的文本生成路径，不修改所有适配器共有的接口。
- **HTTP**：`src/webapi/PeonyAI.Api/Controllers/TasksController.cs`、同一控制器使用的任务请求 DTO、`src/webapi/PeonyAI.Api/Errors/ApiProblemDetailsFactory.cs`、固定错误码对应的 API 本地化资源，以及详细设计中的任务 API 表。
- **桌面与测试**：`src/app/desktop/src/views/home-view.tsx` 及相邻的回复组件或事件归并逻辑、`src/app/desktop/src/styles/app.css` 的回复样式、`src/app/desktop/src/shared/network/` 的任务请求与事件类型、`src/app/desktop/src/shared/i18n/` 的相关资源、`src/app/desktop/tests/agent-composer.spec.ts`、`src/app/desktop/tests/desktop-layout.spec.ts` 的回复工具栏断言、`tests/PeonyAI.Tests/WebApiIntegrationTests.cs` 和 `tests/PeonyAI.Tests/PeonyMafAndModelsTests.cs`。
- **不做**：不动原生连接器、外部 Agent、定时调度、Electron 安全设置、数据库结构或现有任务接口的请求格式。不引入新依赖、数据兼容层或遥测。
- **编码前必读**：[项目总指令](../../../../AGENTS.md)、[Copilot 项目规则](../../../../.github/copilot-instructions.md)、[karpathy-guidelines](../../../../.github/skills/karpathy-guidelines/SKILL.md)、[C# 规范](../../../../.github/instructions/csharp.instructions.md)、[.NET 测试规范](../../../../.github/instructions/dotnet-testing.instructions.md)、[桌面规范](../../../../.github/instructions/desktop.instructions.md)。测试 C# 同时适用 C# 和 .NET 测试规范；新增变更路径前更新本节并补读规则。

## 3. 实施步骤与验证

| 步骤 | 实现要求与位置 | 对应验证 |
| --- | --- | --- |
| 重新生成 | `POST /api/tasks/{id}/replies/{replySeq}/regenerate` 只接受已存在的任务和属于该任务的最近已完成文本轮次。任务服务从事件历史读取源问题和它之前的对话正文，不收客户端传来的提示、权限或附件。返回 `202` 使用现有任务路径作为 `Location`；任务或回复不存在返回 `404`，运行中、陈旧目标或不支持的 Agent 返回 `409`，不改任务或事件。协调器取得独占执行资格后重新校验目标，重新生成不得取消正在运行的普通追问；新追问也不能抢占正在生成的备选。复用内置 Agent 的模型解析与流式输出，不提供工具、不重用会话、与普通追问的请求和会话标识隔离。用独立的生成标记将后续文本、完成或失败事件关联到原问题，不追加 `UserMessageEvent`。 | 真实 SQLite 与受控模型验证事件顺序、原回复保留、上下文截至原问题、不含工具与附件、过期或跨任务目标被拒绝、并发只启动一次。另验证取消和模型失败后原回复可读，不取消相邻执行；历史回放含备选回复。 |
| 赞踩 | `PUT /api/tasks/{id}/replies/{replySeq}/feedback` 接受 `like`、`dislike` 或 `none`，成功返回 `204`。服务通过任务内的完成事件序号验证目标有已完成文本，追加反馈事件；按序回放最后一个值。无有效目标返回 `404`，无效值返回 `400`，不写事件。反馈不改变任务状态、任务列表顺序或模型输入。 | 真实 SQLite 与 HTTP 验证互斥、切换、清除、同轮不同回复独立、跨任务拒绝以及新实例订阅可回放。无反馈的旧任务保持未选中。 |
| 主页工具栏 | 使用共享 `hostClient` 和 SSE，不在渲染层保存对话或反馈；同一提交未完成时锁定对应按钮，失败使用已有轻提示并保留上次服务端状态。赞踩使用 `aria-pressed`，所有标签及错误提示用现有双语资源。保留复制；生成中沿用取消和流式展示，失败时不遮盖原回复。 | Electron 覆盖同一问题下两条回复、无重复提问、赞踩切换与清除、重载回显、提交错误及原复制交互；检查最小窗口、中英文、浅深色和键盘可用。 |

## 4. 验收与交付

首个失败检查用真实 SQLite 和受控模型，验证重新生成成功后没有第二条 `UserMessageEvent`，原回复仍可回放，模型请求不包含任何工具。给聚焦后端测试保留 `TaskReply` 名称前缀；Electron 用例名称含 `reply actions`。从仓库根目录执行：

```shell
dotnet test --project tests/PeonyAI.Tests/PeonyAI.Tests.csproj --filter "FullyQualifiedName~TaskReply"
dotnet build PeonyAI.slnx --configuration Release
npm --prefix src/app/desktop run test:e2e -- agent-composer.spec.ts --grep "reply actions"
npm --prefix src/app/desktop run build
npm --prefix src/app/desktop run lint -- --ignore-pattern 'resources/local-host/**'
npm --prefix src/app/desktop run test
```

默认不需要真实模型密钥，不使用或修改用户现有数据库。完成后更新[桌面实施记录](../implementation-record.md)，注明实际运行结果、模拟与真实验证的边界和未验证事项。

## 5. 已确认范围

首期重新生成只面向内置和自定义 Agent，生成独立文本备选，不重读附件、不执行工具。其他运行时可以点赞和点踩，重新生成留待确认其原生会话与权限能力后再做。
