# Peony AI · 本地任务工作台交互原型

本原型用于评审 Peony AI v2（本地桌面优先、零 Docker、多 Runtime 可切换、通用知识工作台）的交互与视觉设计，不依赖后端服务或 npm 构建，可直接打开或使用任意静态 HTTP 服务预览。

## 本地预览

```bash
python3 -m http.server 6800 --directory prototypes/peonyai-workbench
```

浏览器打开 <http://localhost:6800/> 即可体验：

- 左侧以文件夹分组管理任务，支持折叠侧栏与快捷新建（`⌘N`）
- 底部输入框内直接切换智能体（Peony / Claude Code / Codex / GitHub Copilot）、协作方式与引用文件
- 对话中温和清晰的步骤折叠、操作确认卡片与成果直达卡片
- 右侧按需展开的「成果预览」与「文件改动」面板（支持一键恢复原文件）
- 浅色 / 深色模式、中 / 英文切换与偏好设置弹窗
