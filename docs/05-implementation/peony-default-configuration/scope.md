---
id: peony-default-configuration
title: Peony 默认配置
document_type: scope
status: draft
authors:
  - name: GitHub Copilot
    role: agent
reviewers: []
created: 2026-12-11
updated: 2026-12-11
---

<!-- markdownlint-disable MD025 -->

# Peony 默认配置 · 实施范围

## 1. 目标与依据

- 用户已选定 YAML 单文件维护默认配置，支持初始化到数据库与 UI 修改。
- 依据：`docs/01-requirements/requirements.md` 的内置与自定义 Agent、`docs/03-architecture/architecture.md` 的 Agent 装配、`docs/04-detailed-design/detailed-design.md` 的业务解析与独立执行实例。
- 默认文件是出厂数据来源，数据库是运行时配置来源；时间、目录、执行模式、用户资料与技能扫描结果由代码动态追加。

## 2. 当前基线与复用

| 路径 / 符号                                    | 当前能力                             | 复用或调整方式                                                       |
| ---------------------------------------------- | ------------------------------------ | -------------------------------------------------------------------- |
| `src/core/PeonyAI/Agents/PeonyAgentAdapter.cs` | 拼接固定基础指令与动态上下文         | 基础指令来自配置，保留动态上下文与安全边界                           |
| `src/core/PeonyAI/Agents/PeonyAgentFactory.cs` | 创建配置独立的执行实例               | 同时用于内置配置，不向通用运行请求加入配置                           |
| `src/core/PeonyAI/Services/AgentResolver.cs`   | 统一解析任务、续聊与定时执行的 Agent | 默认 Peony 与未知 ID 回退使用已保存的内置配置                        |
| `IUserDefinedAgentRepository`                  | 智能体定义读写                       | 默认 Peony 与其他自定义智能体共用模型、实体、表和仓储                |
| `src/core/PeonyAI/Services/AgentService.cs`    | 智能体目录与编辑                     | 初始化缺失的 `id=peony` 定义，复用现有更新接口，保护默认记录不被删除 |
| `src/app/desktop/src/views/settings-view.tsx`  | 智能体编辑表单与运行时列表           | 默认 Peony 卡片复用同一编辑表单，不重复展示定义                      |

- 确需新增：中文 YAML 默认文件及完整 YAML 读取实现；直接反序列化为 `UserDefinedAgent`，不新增配置模型、服务或 API。
- 不复用技能扫描器的逐行元数据读取作为 YAML 解析器，避免错误处理多行指令与列表。

## 3. 范围

- 包含：名称、描述、配色、默认模型、指令与技能列表；YAML 正文使用多行 Markdown 文本。
- 包含：`id=peony` 定义缺失时初始化；已存在时不覆盖，包括已有其他自定义智能体的数据库。
- 包含：UI 修改持久化，重启后保留，后续执行使用最新配置；内置 Peony 不重复列入自定义列表，不允许删除。
- 不包含：用户 API Key、外部运行时配置、任务动态上下文持久化到默认文件、文件热更新、YAML 导入导出界面、恢复默认按钮、独立 Markdown 预览功能。
- 不包含：修改用户数据库、停止当前 Aspire 实例、修复既有时区或 SQLite 测试清理问题。

## 4. 决策更新

- Owner 明确：Peony Agent 就是 `UserDefinedAgent`，不再建立重复配置实体。
- 默认定义保存到已有智能体表，初始化只补缺失记录；已有编辑值不覆盖。YAML 不是运行时第二配置源。
- 默认与自定义智能体经同一 resolver 和工厂创建独立执行实例，各自使用自己的指令；共享动态上下文，不叠加默认 Peony 指令。
- 本轮 UI 复用已有编辑表单，不额外增加 Markdown 预览或恢复默认功能。

## 5. 完成条件

- 发布产物包含 YAML 资源，完整解析中文多行指令与技能列表；默认文件不含凭据和个人路径。
- 真实 SQLite 验证首次初始化、已有其他智能体时初始化、重复初始化不覆盖编辑值。
- 任务创建、续聊、定时执行与未知 ID 回退使用相同内置配置；显式模型覆盖仍优先。
- 桌面端可编辑并保存内置配置，不产生重复选择项或删除入口，满足双语与浅深色要求。
- 对应构建、行为测试和 UI 检查通过；环境缺口如实记录。
