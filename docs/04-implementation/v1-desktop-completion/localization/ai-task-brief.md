---
id: v1-localization
title: 补齐桌面双语文案
document_type: task-brief
status: draft
reviewers: []
---

# 补齐桌面双语文案 · AI 任务简报

依据：[实施范围](../scope.md)。允许修改 `src/app/desktop/src/shared/i18n/`、桌面自有文案的调用位置和相关桌面测试。不翻译用户数据、模型内容和后端消息，不改持久化频率值、状态码或接口格式。

按页面将标题、字段、占位、提示和固定状态显示从硬编码接入 `zh-CN` 与 `en-US` 资源。首个检查用现有 Playwright 布局测试验证定时任务和 MCP 表单切换语言后仍显示正确标签，随后覆盖四个一级页面及本批新增交互，在浅深色和窄窗口验证无文案截断。
