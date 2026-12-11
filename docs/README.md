# Peony AI 文档

本目录保存产品需求、架构、详细设计与实施材料。工程边界以 [AGENTS.md](../AGENTS.md) 为准；设计描述目标与契约，是否已交付以代码和实际验证证据为准，不把草案视为已实现。

## 阅读入口

| 文档                                                                          | 内容                                   |
| ----------------------------------------------------------------------------- | -------------------------------------- |
| [需求说明](01-requirements/requirements.md)                                   | 产品定位、核心场景、需求与范围边界     |
| [架构设计](03-architecture/architecture.md)                                   | 模块与进程职责、依赖、安全和运行架构   |
| [详细设计](04-detailed-design/detailed-design.md)                             | 关键契约、流程、数据模型与界面规范     |
| [智能体工作模式与权限模型](04-detailed-design/agent-modes-and-permissions.md) | 待评审的专题设计，不代表当前实现       |
| [实施细则](05-implementation/README.md)                                       | 功能实施的复用盘点、范围确认与交付验证 |

保留现有 `01`、`03`、`04`、`05` 目录，不为补齐编号创建空阶段。

## 模板选择

| 模板                                                         | 何时使用                                                              |
| ------------------------------------------------------------ | --------------------------------------------------------------------- |
| [需求说明](_templates/requirements.template.md)              | 新增或调整用户行为、范围及验收条件                                    |
| [架构说明](_templates/architecture.template.md)              | 模块、依赖或进程边界需要说明                                          |
| [详细设计](_templates/detailed-design.template.md)           | 关键契约、流程和状态需要落实到编码                                    |
| [数据库设计](_templates/database-design.template.md)         | 复杂表关系、Provider 差异或迁移需要独立说明；简单变化写入详细设计即可 |
| [实施范围](_templates/implementation-scope.template.md)      | 功能实施前确定目标、复用、新增部分和任务拆分                          |
| [任务简报](_templates/implementation-task-brief.template.md) | 明确单一执行任务的文件边界、实现步骤及验收                            |
| [实施记录](_templates/implementation-record.template.md)     | 记录当前实现、实际验证、偏差与剩余缺口                                |

按需选择模板，优先更新已有文档；空章节和无关条目直接删除，不必填写“无”。简单变化写入已有文档，不为填模板新增功能、抽象或独立材料。功能实施遵循实施细则，普通小修不另写总结。

## 元数据与引用

- 设计与实施文档使用八个顶层字段：`id`、`title`、`document_type`、`status`、`authors`、`reviewers`、`created`、`updated`；导航 README 不套用模板。
- `id` 使用有含义的名称，`document_type` 使用模板类型；作者和日期如实填写，未知时留空，不补造历史。
- `status` / `reviewers` 由 Owner 人工维护，AI 不代签，也不因整理文档改变评审状态。
- 文档关联使用真实相对路径、章节和条目名称，不另设需求、决策或上下游编号体系。

## 维护原则

- 需求、架构和详细设计反映当前有效内容；真实确认的变更追加到已有文档的“决策更新”，不保留相互矛盾的方案作为正文。
- 实施记录区分已实现、已验证和待补事项；未执行或失败的检查如实标明环境与结果。
- 通用工程规则直接引用，不在各模板重复维护；只在内容确需独立维护时拆分文档。
- 使用简体中文 Markdown、Mermaid 图、UTF-8 无 BOM；行尾与缩进遵循仓库配置。
