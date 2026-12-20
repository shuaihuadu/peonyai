---
id: v1-schedule-editing
title: 编辑已保存的定时计划
document_type: task-brief
status: draft
reviewers: []
---

# 编辑已保存的定时计划 · AI 任务简报

依据：[实施范围](../scope.md)。允许修改 `src/app/desktop/src/views/schedules-view.tsx`、相关 i18n 资源和桌面测试；沿用 `hostClient.saveSchedule`，不改调度算法或保存接口。

在已有计划行增加编辑入口，回填同一表单并保留原 ID、启停状态和执行摘要；取消不写入。首个检查用 Playwright 验证编辑表单回填、保存请求更新原计划且不新增，随后重新读取并验证显示。继续覆盖新增与立即运行不受影响。
