---
id: peony-default-configuration-implementation
title: 默认配置初始化与编辑
document_type: task-brief
status: draft
authors:
  - name: GitHub Copilot
    role: agent
reviewers: []
created: 2026-12-11
updated: 2026-12-11
---

<!-- markdownlint-disable MD025 -->

# 默认配置初始化与编辑 · AI 任务简报

## 1. 目标与依据

将中文 YAML 出厂定义导入已有智能体表，并使 UI 保存的定义参与实际执行。默认 Peony 就是 `UserDefinedAgent`；复用盘点与 Owner 已明确的边界见 [实施范围](../scope.md)。

## 2. 修改范围

- `src/core/PeonyAI/Agents/PeonyAgent/`：新增默认 YAML 与读取实现，发布时包含资源。
- `src/core/PeonyAI/Services/`：复用 `AgentService` 初始化与编辑，调整 `AgentResolver` 读取同一仓储。
- `src/core/PeonyAI/Agents/PeonyAgentAdapter.cs`、`PeonyAgentFactory.cs`：复用独立实例，每个定义使用自己的指令，共享动态上下文。
- 核心项目文件、`GlobalUsings.cs` 与中央包配置：仅增加完整 YAML 解析所必需的依赖与资源配置，版本在编码前核对。
- `src/webapi/PeonyAI.Api/`：现有 Agent Controller、宿主初始化与 DI 的最小接入。
- `src/app/desktop/src/`：设置页、共享网络类型与客户端、相关本地化。
- `tests/PeonyAI.Tests/`、`src/app/desktop/tests/`：复用邻近测试，补充配置生命周期与执行验证。
- `docs/03-detailed-design/detailed-design.md` 与本功能实施材料：同步已确认的行为和实际证据。
- 禁止调整外部适配器契约、审批与目录保护；不改动用户已有无关修改。

## 3. 实施步骤与验证

| 步骤 | 实现要求 | 对应验证 |
| --- | --- | --- |
| 默认来源 | 完整 YAML 解析；中文 Markdown 指令保持换行；嵌入资源避免个人绝对路径 | 默认文件解析测试与资源存在检查 |
| 配置生命周期 | 通过现有智能体仓储补缺失的 `peony` 定义；不覆盖已有定义 | SQLite 初次、重复、已有其他智能体与修改后重启测试 |
| 执行接入 | 内置配置通过 resolver 与工厂创建实例；保留自定义配置和显式模型优先级 | 实际模型请求中的指令、名称与模型断言 |
| API 与 UI | 默认卡片复用现有编辑表单与更新接口；不允许删除、不产生重复选项 | HTTP 保存和读取测试、桌面交互验证 |

## 4. 验收与交付

- 复用 `PeonyMafAndModelsTests.cs`、`EntityFrameworkRepositoryTests.cs` 与 `WebApiIntegrationTests.cs` 的相关测试基础。
- 后端运行最窄 MSTest 筛选并构建相关项目；当前 Aspire 锁定输出时使用独立临时输出目录，不停止用户实例。
- 桌面端运行 `npm --prefix src/app/desktop run build`、`npm --prefix src/app/desktop run lint` 与相关 Vitest / Playwright 检查。
- 不修改用户实际数据库；测试使用独立 SQLite 数据库。未运行的数据库 Provider 或 Electron 路径明确说明。
- 编码后维护本功能的实施记录，仅写实际完成和验证结果，不代签人工确认字段。

## 5. 决策更新与风险

- Owner 已纠正模型边界：默认 Peony 与其他智能体共用 `UserDefinedAgent`，不新增实体、表、迁移、配置服务或专用设置键。
- 初始化仅按默认 ID 是否缺失判断，不要求整表为空；已有默认定义不得覆盖。
- 默认与自定义指令不能重复或互相污染，保留独立实例回归。
- YAML 依赖应使用现有完整解析器或新增最小依赖，不手写通用 YAML 解析。

## 6. 实施与验证记录

- 默认 YAML 直接反序列化为 `UserDefinedAgent`；`AgentService.InitializeAsync` 仅补缺失的 `peony` 记录，已有定义不覆盖。
- 已移除重复配置模型、独立配置服务、应用设置键与专用 API；默认卡片复用现有智能体编辑表单和更新接口。
- resolver 为默认与自定义定义创建独立执行实例；任务创建、续聊与定时执行复用同一解析路径。显式模型优先，各定义指令互不叠加。
- `dotnet build src/webapi/PeonyAI.Api/PeonyAI.Api.csproj -c Release --nologo` 通过。
- `PeonyMafAndModelsTests`、`EntityFrameworkRepositoryTests` 与 `WebApiIntegrationTests.Agents_` 共 54 项通过；1 项真实 Azure CLI 推理测试因缺少环境配置跳过。测试使用独立临时输出与数据库，不停止 Aspire。
- 桌面端构建通过；真实 Electron + API + SQLite 回归通过，覆盖默认指令编辑保存、页面重载保留、默认选项唯一及无删除入口，并查看了编辑页截图。
- 修改文件的 ESLint 通过；全量 lint 因扫描到打包目录内 Copilot SDK 声明文件而报错，未修改这些无关文件。
- 未验证 PostgreSQL / SQL Server 实库、Linux / macOS 运行与真实 Azure 模型调用；已有编辑表单的全面双语化不在本轮范围，新保存提示支持中英文。
