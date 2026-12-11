---
id: persistence-migrator
title: 持久化项目统一命名与独立迁移入口
document_type: scope
authors:
  - name: GitHub Copilot
    role: agent
created: 2026-12-11
updated: 2026-12-11
---

## 1. 目标与依据

按 Owner 已确认的范围，新增 `PeonyAI.Migrator`，统一持久化项目为 `PeonyAI.Persistence.EntityFrameworkCore` 及其三个 Provider。
模块边界遵循 [AGENTS.md](../../../AGENTS.md)。后续已确认的 DataSeeding 与启动编排调整见第 6 节，覆盖首轮保留 API 初始化的边界。

## 2. 首轮基线与复用

- `IDatabaseMigrator` / `DatabaseMigrator`：直接复用现有 EF 迁移、历史检查及官方种子回调。
- `PeonyAIBuilderExtensions.UsePersistence`：复用 SQLite、SQL Server、PostgreSQL 配置与仓储注册。
- API 启动入口：保留自动迁移及默认 Agent 的业务初始化。
- 参考 AI Gateway Migrator 的 Worker 模式，完成后退出；不复制其安全和账号初始化模块。

## 3. 首轮范围

- 新增一次性 Worker 可执行入口，成功退出码为 0，失败或取消为非零。
- 更新四个项目的目录、项目名、程序集、命名空间、引用、友元声明及相关文档。
- 保留表结构、迁移 ID、历史数据和现有种子规则，不增加旧名称兼容层。
- 不接入 Aspire 编排，不改变桌面启动流程，不修改用户数据库。

## 4. 完成条件

- 全解决方案 Release 构建通过，持久化及 HTTP 回归通过。
- 独立 SQLite 首次、重复执行和已有数据保留可验证。
- 非法配置及无迁移历史的已有数据库执行失败，返回非零且不泄漏凭据。
- 三个 Provider 的迁移模型未发生结构变化。

## 5. 决策更新

- 2026-12-11：Owner 确认上述范围；保留 API 自动迁移，独立入口只复用已有 EF 迁移与种子，不装配 Agent 运行时。
- 2026-12-11：Owner 进一步确认「启动 API 前执行 Migrator」，将集中默认数据与 Aspire/Electron 前置迁移纳入本轮；本决策覆盖首轮保留 API 自动迁移、不调整启动流程的边界。
- 2026-12-11：Owner 指定默认定义资源目录改为 `DataSeeding/Agents/`，名称为 `Peony Agent`、ID 为 `peony-agent`；底层运行时 ID 仍为 `peony`，不自动改写已有用户定义。

## 6. DataSeeding 补充范围

Owner 要求参考 AI Gateway 的 `DataSeeding` / `IDatabaseSeedDataContributor`，将全部初始化数据集中到 Migrator，并已确认启动 API 前执行 Migrator。以下范围已实施。

### 当前能力与复用

- `DatabaseMigrator`：继续负责数据库结构迁移和历史检查，不重复实现迁移器。
- `SeedingData` / `WorkspaceDatabaseInitializer`：迁移现有默认 Profile、Skills 内容与空表补种规则，保留固定标识和用户编辑。
- `AgentService.InitializeAsync` / `PeonyAgentDefaults`：迁移默认 Peony YAML 及缺失 `peony-agent` 定义的初始化；继续使用 `UserDefinedAgent` 与既有仓储，不新增平行配置实体。
- `AgentResolver` / `PeonyAgentAdapter`：移除隐式加载默认 YAML 的回退，只消费业务选择的已持久化定义。
- `PeonySqliteStore.EnsureDefaultSeedDataAsync`：移除另一套 Profile/Skills 初始化内容，保留旧存储的表结构与 CRUD，不删除旧存储。
- AI Gateway：参考共享 Contributor 契约、按注册顺序执行和 Migrator 内注册的组织方式；不复制账号、权限、签名或 Serializable 事务等项目特有逻辑。

### 实施边界

- 在共享持久化项目定义 `IDatabaseSeedDataContributor` 和薄的迁移后种子执行入口；所有具体 Contributor、默认数据及 YAML 放在 `PeonyAI.Migrator/DataSeeding/`。
- Migrator 先迁移，再按注册顺序初始化默认 Profile、Skills 和 Peony 定义；重复执行不覆盖已有数据，异常或取消保持非零退出。
- 移除 EF 上下文的种子回调、旧 SQLite 重复补种与核心默认 YAML 回退；单独执行 EF 迁移只处理结构。`AgentService.InitializeAsync` 保留公共签名，但仅验证默认定义已存在，不写入默认数据。
- Aspire 使用 `WaitForCompletion` 等待迁移成功；Electron 打包启动分支先执行迁移程序，再启动 API。两者使用相同数据目录与数据库配置，失败时不启动 API；API 不引用 Migrator 可执行项目。
- 发布脚本同时发布自包含 API 与 Migrator，复用既有 `local-host` 资源打包目录。
- 除 Owner 指定的默认 Agent 定义 ID 外，不改变数据库结构、迁移 ID、其他默认标识或 UI 编辑接口，不创建新的 Agent 实体或默认模型配置，不操作用户数据库。

### 验收与限制

- 手动启动 API 时先以相同配置执行 Migrator；开发编排及打包桌面入口已自动前置。
- 验证独立结构迁移不插入默认数据；Migrator 首次运行建立完整默认数据，重复运行保留编辑，空表或缺失 Peony 定义按既有规则补种。
- 验证 Contributor 按注册顺序执行、取消与失败退出、无迁移历史数据库保护，以及 API/桌面首次启动行为；三个 Provider 的模型仍无结构变化。
- 本轮验证结果及未验证事项记录于 [任务简报](ai-task-brief.md#7-dataseeding-实施结果)。未停止或重启现有 Aspire，新编排在下次启动时生效。
