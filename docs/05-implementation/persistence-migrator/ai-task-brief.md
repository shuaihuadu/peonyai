---
id: persistence-migrator-task
title: 独立迁移 Worker 与持久化命名统一
document_type: task-brief
authors:
  - name: GitHub Copilot
    role: agent
created: 2026-12-11
updated: 2026-12-11
---

## 1. 目标与依据

实施 [已确认范围](scope.md)，复用现有迁移器及 Provider 配置，不建立重复迁移框架。

## 2. 修改范围

- 新增 `src/providers/persistence/PeonyAI.Migrator/`。
- 将旧持久化项目统一为 `PeonyAI.Persistence.EntityFrameworkCore` 前缀，同步源码、解决方案引用及文档。
- 复用现有测试项目验证；不修改业务实体、数据库表或迁移内容。
- 不覆盖用户既有工作，不停止正在运行的 Aspire，不增加新依赖版本。

## 3. 实施步骤与验证

1. 新增迁移 Worker，立即构建该项目。
2. 统一四个项目名称、命名空间和引用，运行全解决方案 Release 构建。
3. 使用独立 SQLite 验证首次与重复迁移、数据保留、失败退出码及配置错误脱敏。
4. 执行持久化与 HTTP 回归，检查各 Provider 的迁移模型及文档引用。

## 4. 验收与交付

成功执行后退出码为 0，失败或取消为非零。按后续确认范围，数据库结构迁移与默认数据初始化统一由 Migrator 执行，API 仅验证默认定义已存在。
验证结果追加在本文，不代填人工审核字段。SQL Server/PostgreSQL 无可用测试实例时明确记录实库验证缺口。

## 5. 运行方式

```sh
dotnet run --project src/providers/persistence/PeonyAI.Migrator/PeonyAI.Migrator.csproj -c Release
```

- 沿用 API 的 `PEONYAI_DATA_DIR` / `PeonyAI:DataDirectory`；未指定时使用系统应用数据目录下的 `PeonyAI/peonyai.db`。
- `PEONYAI_DATABASE_PROVIDER` / `PeonyAI:Database:Provider` 默认 `Sqlite`，也支持 `SqlServer` 和 `PostgreSql`。
- 连接通过 `PEONYAI_DATABASE_CONNECTION_STRING` / `PeonyAI:Database:ConnectionString` 配置；服务器型 Provider 必须显式指定服务器和数据库。凭据不要提交到仓库。
- 完成结构迁移和 Contributor 初始化后退出；重复执行不覆盖已有用户数据。默认 Profile、Skills、Peony YAML 和解析均在 Migrator 的 `DataSeeding` 中。
- 默认 Agent 定义来自 `DataSeeding/Agents/default.yaml`，名称为 `Peony Agent`、ID 为 `peony-agent`；运行时仍为 `peony`。补种按 YAML 的 ID 判断缺失，不改写已有用户定义。
- Aspire 与打包桌面启动时自动先执行 Migrator；手动启动 API 时须先执行上述命令，并使用相同数据目录及数据库配置。

## 6. 首轮实施验证记录

- 2026-12-11：独立 Worker 已加入解决方案，四个持久化项目的目录、程序集、命名空间、引用和友元声明完成同步，不增加旧名称兼容层。
- 完整解决方案 Release 构建通过；持久化与真实 HTTP 回归共 53 项全部通过，其中新增真实 Migrator 进程测试 7 项。
- 进程测试覆盖首次建库、重复迁移保留用户编辑、无迁移历史数据库拒绝接管且原数据不变，以及非法 Provider/连接配置的非零退出与凭据脱敏。
- 实测发现 `Host.RunAsync` 会释放宿主；已改为运行前获取 Worker 实例，结束后读取退出码，并通过相同进程回归。
- 三个 Provider 的 `dotnet ef migrations has-pending-model-changes` 均无模型变化；CLI 提示工具 11.0.0 低于运行时 11.0.1，本次未升级依赖。
- 未运行 SQL Server/PostgreSQL 实库建库迁移；这些 Provider 当前仅验证构建、配置拒绝和迁移模型一致性。未修改用户数据库，未停止现有 Aspire，未改变桌面启动流程。

## 7. DataSeeding 实施结果

对应 [补充范围](scope.md#6-dataseeding-补充范围)。Owner 已确认启动 API 前执行 Migrator，以下为本轮实际结果，不替代人工审核。

1. 共享 `IDatabaseSeedDataContributor` 与 `DatabaseMigrationExecutor` 复用原迁移器；先处理结构，再按注册顺序执行 Contributor，异常与取消传播。
2. Profile、Skills 的空表补种及缺失 Peony 定义补种集中到 Migrator。继续使用现有实体和仓储，保留固定标识，不覆盖用户编辑，不添加默认模型。
3. 移除 EF 种子回调、旧 SQLite 重复种子和核心 YAML；业务初始化方法只验证已存在定义，不再出厂补种或隐式回退。
4. Aspire 等待 Migrator 成功退出；Electron 打包启动分支先运行迁移程序，发布脚本同时打包 API 和 Migrator。

### 本轮验证

- 完整解决方案 Release 构建、桌面 TypeScript/Vite 构建及 Windows 双程序自包含发布通过。
- 仓储、真实 HTTP 与业务 Agent 解析共 55 项通过，包含 7 项 Migrator 真实进程测试；验证首次建库、重复执行保留编辑、空表补种、结构迁移不补种及错误退出保护。
- Contributor 顺序、迁移与种子失败短路、三阶段取消传播共 6 项通过；旧 SQLite 存储的结构、CRUD、兼容升级及备份共 8 项通过。
- Electron E2E 共 3 项通过：隔离 bootstrap 加载真实主进程的打包启动分支和已发布程序，首次建库后启动 API；迁移失败不启动 API；原模型与默认 Agent 的 IPC 编辑、保存、重载保留。
- 桌面源码 lint 通过。原始 `eslint .` 会扫描发布生成的第三方 Copilot SDK 并报错；验证使用 `npm --prefix src/app/desktop run lint -- --ignore-pattern "resources/local-host/**"` 排除生成资源，未修改第三方源码。
- 三个 Provider 的 `dotnet ef migrations has-pending-model-changes` 均无模型变化；使用 `--configuration Release`，工具 11.0.0 低于运行时 11.0.1 的提示保留，未升级依赖。

### 验证缺口

- 扩展核心回归共 41 项：31 项通过，1 项 Azure 实际推理因缺少显式配置跳过；9 项失败均在未修改的 `ExtensionsAndSchedulingTests`，包含 SQLite 清理文件锁以及两项时区断言，未改动这些测试或相关逻辑。
- SQL Server/PostgreSQL 未运行实库迁移；Windows 安装器安装、macOS/Linux 打包启动未实测。Electron 验证使用隔离 bootstrap，不等同于安装器端到端安装验证。
- Aspire 前置编排已构建验证，未重启用户正在运行的任务，因此新编排的实际资源生命周期尚未实测；下次启动时生效。
- 未修改用户数据库，未提交、推送或创建 PR，不代填人工审核字段。
