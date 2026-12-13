---
name: feature-dev
description: Peony AI 的标准功能实施工作流。用户在 PeonyAI 中要求开始实施、开发新功能、推进阶段或模块（核心、外部智能体适配器、持久化、WebApi 或桌面端）时必须使用。先读实施总则、盘点可复用能力并请用户确认，在 docs/04-implementation 中编写实施文档，编码全程遵循 karpathy-guidelines 并完成验证闭环。
---

# Peony AI 标准实施工作流

规范 Peony AI 功能与模块的实施，遵守现有架构、编码规则、产品范围与测试要求，避免重复实现、越层调用和未经确认的扩展。

现阶段我们系统是全新开发的，在实施的过程中，默认不需要考虑旧的数据的兼容性。你在开始设计实施方案的时候，需要向用户确认是否有兼容旧数据或者旧逻辑的要求。

## 1. 编码前读取规则与设计

分析方案或修改业务代码前，必须读取：

1. [实施细则与统一工程要求](../../../docs/04-implementation/README.md)。
2. [项目职责与依赖边界](../../../AGENTS.md)和 [Copilot 项目规则](../../copilot-instructions.md)。
3. [karpathy-guidelines](../karpathy-guidelines/SKILL.md)。
4. 本任务直接相关的 [需求](../../../docs/01-requirements/requirements.md)、[架构](../../../docs/02-architecture/architecture.md)及 [详细设计](../../../docs/03-detailed-design/detailed-design.md)，包括相关专题文档和 ADR。
5. 按变更路径读取 [C#](../../instructions/csharp.instructions.md)、[桌面端](../../instructions/desktop.instructions.md)或 [.NET 测试](../../instructions/dotnet-testing.instructions.md)规范。

涉及 UI 时核对现有桌面端实现和 [交互原型说明](../../../prototypes/peonyai-workbench/README.md)。原型只用于交互与视觉参考，产品代码不得引用原型源码；业务行为以需求和设计为准。

## 2. 盘点可复用能力并取得确认

在设计新类型或编码前，检查任务所在模块及相邻调用路径，列出已有能力：

- Abstractions：统一适配契约、事件流、审批、Tools、Skills、MCP 与仓储接口。
- 核心：内置 Peony Agent、模型 Provider、业务服务、调度与现有注册扩展。
- 外部适配器：各独立运行时项目及共享 Agent Client Protocol 支持。
- 持久化：现有 Entity、映射、仓储、迁移、种子与 Provider 注册。
- WebApi：现有 Controller、请求绑定、认证、错误映射、SSE 与取消传播。
- 桌面端：现有组件、共享网络层、状态管理、i18n、Electron IPC 与 preload 接口。

输出复用清单，包含真实路径或符号、当前能力、直接复用或轻量扩展方式，以及确需新增的部分。显式请用户确认复用方案和待决边界；确认前不写业务代码或重复新建同功能类型。

## 3. 编写实施文档并确认范围

每项功能的实施文档放入 `docs/04-implementation/<feature-name>/`，复用已有功能目录，不重复建立同一功能的文档。

- `scope.md`：按 [实施范围模板](../../../docs/_templates/implementation-scope.template.md)记录目标、当前基线、复用盘点、不做范围、子任务与待确认项。
- `<task-name>/ai-task-brief.md`：按 [任务简报模板](../../../docs/_templates/implementation-task-brief.template.md)记录单一工程目标、上游依据、允许修改文件、新增类型及目录、实现要求、测试与验收命令。
- `implementation-record.md`：按 [实施记录模板](../../../docs/_templates/implementation-record.template.md)维护已实现事实、实际验证证据、缺口与后续任务。

实施范围文档补充复用清单；任务简报的实现要求列明分层类型与文件路径，并采用“实施步骤 → 具体验证”的计划。不把计划写成已完成事实。

得到用户对复用清单、待确认项和实施文档的确认后才开始编码。人工确认字段 `status` / `reviewers` 不由 Agent 代签。

## 4. 编码全程遵循 karpathy-guidelines

1. 明确假设：发现设计缺失、冲突或需要改变架构边界时，说明影响和替代方案并取得 Owner 确认。
2. 简单优先：只实现已确认范围，不增加推测性抽象、配置、兼容层或扩展点。
3. 最小改动：复用已确认能力，保持既有风格，不顺手清理无关模块或覆盖用户改动。
4. 目标驱动：先定义可观察行为和最窄验证；首次实质改动后立即验证，再继续相邻步骤。
5. 遵守项目红线：保持 API、核心、适配器和 Provider 单向边界，以及 Electron 进程安全、本地宿主认证、双语 UI 和凭据安全。

实施中需要扩大已确认范围时，先更新文档并请求确认，不自行扩大任务。

## 5. 验证与交付

- C# 变更必须构建相关项目，并运行任务相关的 MSTest 行为测试；共享契约或跨项目变更再运行相应全解决方案构建与回归。
- 持久化、事务或并发变更使用相应关系数据库验证，不能以 Mock 或内存实现代替数据库约束证明。
- 桌面端变更运行现有 npm 构建、lint 和相关 Vitest / Playwright 测试；涉及原生能力时验证实际 Electron 路径，不以浏览器模拟替代。
- 更新实施记录中的实际命令、结果、偏差与未验证项，对照 [交付自检清单](../../../docs/04-implementation/README.md#交付自检)收口。
- 环境阻塞时说明前置条件和未验证风险，不伪称通过，不改弱有效断言或静默跳过测试。
- 最终汇报修改范围、验证结果和剩余缺口。未经用户要求不提交、不推送、不创建 PR。
