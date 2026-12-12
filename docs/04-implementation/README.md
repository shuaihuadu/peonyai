# Peony AI 实施细则

本目录承接需求、架构与详细设计，保存未来功能开发的实施范围、任务简报和实施记录。开始功能实施前必须阅读本文，并执行 [feature-dev](../../.github/skills/feature-dev/SKILL.md) 与 [karpathy-guidelines](../../.github/skills/karpathy-guidelines/SKILL.md)。

文档用途与维护约定见 [文档入口](../README.md)。工程边界遵循 [AGENTS.md](../../AGENTS.md)，按变更路径使用 [C#](../../.github/instructions/csharp.instructions.md)、[桌面端](../../.github/instructions/desktop.instructions.md)和 [.NET 测试](../../.github/instructions/dotnet-testing.instructions.md)规则，不在本文重复。

## 文档组织

```text
docs/04-implementation/
  README.md
  <feature-name>/
    scope.md
    implementation-record.md
    <task-name>/
      ai-task-brief.md
```

- `scope.md` 使用 [实施范围模板](../_templates/implementation-scope.template.md)，补充已有能力的路径、现状、复用方式和确需新增的部分。
- `ai-task-brief.md` 使用 [任务简报模板](../_templates/implementation-task-brief.template.md)，明确设计依据、文件边界、实现要求及验收方式。
- `implementation-record.md` 使用 [实施记录模板](../_templates/implementation-record.template.md)，只记录可核实的实现与验证证据。
- 目录使用有业务含义的 `kebab-case` 名称，优先更新已有材料。只有任务确需独立执行时才增加子任务目录，不为模板拆任务。
- 普通小修不另建实施材料；功能实施所需材料按上述工作流准备，各章节按实际需要裁剪。

## 实施前确认

1. 阅读本任务相关的规则、需求、架构和详细设计。
2. 检查负责行为的现有实现与相邻调用路径，列出复用清单和新增部分。
3. 编写或补全实施范围与任务简报，明确做什么、不做什么、前置依赖及待决参数。
4. 请用户确认复用清单、待确认项与实施文档；确认前不开始业务编码。

确认后按“最小实现 → 最窄验证 → 下一步骤”推进。遇到上游冲突、架构调整或范围扩大时先说明影响并重新确认。

## 验证要求

- C# 改动后运行相关项目的 `dotnet build`，执行相关 MSTest 行为测试并确认实际发现和运行。共享或跨项目变更按影响范围运行 `dotnet build PeonyAI.slnx` 及回归。
- 持久化、事务、迁移或并发变更验证数据库实际语义。使用相关 Provider 的独立测试数据库；不得直接修改用户现有数据或以 Mock 代替关系数据库约束验证。
- 桌面端从仓库根目录使用 `npm --prefix src/app/desktop run build`、`npm --prefix src/app/desktop run lint` 和相关测试。已有 `build` 包含 TypeScript 检查，不假设存在独立 `typecheck` 脚本。
- UI 验证覆盖相关交互、双语、浅深色、桌面及窄窗口布局和控制台错误；涉及 IPC、凭据或宿主生命周期时执行实际 Electron 验证。
- 先运行最窄且能验证当前行为的检查，再执行必要的构建与回归；不因检查通过而扩大任务。
- 环境不足时记录未验证事项与前置条件，不伪造通过、不跳过或删弱有效测试。修复原有失败测试遵守测试规则，不擅自改业务代码。

## 交付自检

- 实现与已确认的需求、设计和范围一致，没有未批准的相邻功能。
- 修改符合任务边界与对应路径规则，无无关清理或推测性抽象。
- 相关行为与风险已验证，未验证项说明原因。
- 实施记录如实列出实际命令、结果、偏差、环境阻塞和剩余缺口。
- 文档遵循入口约定，人工签字字段未被代签。
- 未经明确要求不提交、不推送、不创建或合并 PR；Git 操作遵守 [CONTRIBUTING.md](../../CONTRIBUTING.md)。
