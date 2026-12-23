---
id: desktop-logo-integration
title: 应用 Logo 与新建任务动画
document_type: task-brief
status: draft
authors:
  - name: GitHub Copilot
    role: agent
reviewers: []
created: 2026-12-23
updated: 2026-12-23
---

# 应用 Logo 与新建任务动画 · AI 任务简报

## 1. 目标与依据

- 依据[实施范围](../scope.md)、[需求说明](../../../01-requirements/requirements.md)、[桌面架构](../../../02-architecture/architecture.md)与[详细设计](../../../03-detailed-design/detailed-design.md)。本次是品牌资源和新建任务空态的局部调整。
- 原型基线为 `24ce09c`；复用[静态字形](../../../../prototypes/logo/app-logo.svg)与[精选动画](../../../../prototypes/logo/animations/index.html)。保持十套效果、顺序编号和三秒时长，不重新设计。
- [主页](../../../../src/app/desktop/src/views/home-view.tsx)已有 96px Logo 位置；[Electron 主进程](../../../../src/app/desktop/electron/main.ts)和[打包配置](../../../../src/app/desktop/package.json)已有两种 PNG 路径，优先保留引用与规格。

## 2. 修改范围

- 允许修改：桌面端 `public/logo.svg`、`public/logo.png`、`public/logo-mac.png`、`src/views/home-view.tsx`、与 Logo 展示直接相关的 `src/styles/app.css`、现有 `tests/desktop-layout.spec.ts`。
- 允许新增：应用自有十套动画资源、单一 Logo 播放组件及聚焦 Vitest；资源生成脚本仅在没有可复用工具且需要保证静态字形和图标一致时添加。明确位置后再编码。
- 本次新增位置：`src/views/logo-animation.tsx`、同目录 `logo-animation.test.tsx`、`logo-animations/01.svg` 至 `10.svg` 以及 `scripts/generate-logo-assets.mjs`。SVG 在构建时作为可信本地资源导入，组件等待所有动画的 `finished` 信号，不使用轮播计时器。
- 禁止修改：任务执行与创建逻辑、后端、存储、权限、Electron 安全配置、官网、发布标识、依赖框架；产品运行时不读取 `prototypes/*`。不新增全局状态或动画设置。
- **编码前必读**：[AGENTS.md](../../../../AGENTS.md)、[项目指令](../../../../.github/copilot-instructions.md)、[功能实施流程](../../../../.github/skills/feature-dev/SKILL.md)、[最小改动规范](../../../../.github/skills/karpathy-guidelines/SKILL.md)、[桌面规范](../../../../.github/instructions/desktop.instructions.md)。手工文本修改使用补丁，保留主题 token、双语和既有尺寸。

## 3. 实施步骤与验证

| 步骤 | 实现要求 | 对应验证 |
| --- | --- | --- |
| 静态资源 | 替换原 SVG 与平台 PNG；保留新 P 的路径、圆端点与品牌色，保留平台图标尺寸、透明背景或容器规范 | 比较 SVG 路径；检查 PNG 尺寸和实际渲染；确认既有引用仍指向有效资源 |
| 播放组件 | 首次随机选择 01 至 10；以一轮实际播放结束为切换边界，随机选择除当前外的九套之一；保留完整三秒周期，不被输入或页面重渲染重置 | 受控随机数验证初选、候选覆盖与不连续重复；结束事件仅触发一次切换；实测每套播放时长 |
| 页面接入 | 在现有 96px 空态位置替换旧花瓣图；离开空态清理播放与监听，返回重新开始；减少动态效果显示静态 P，偏好变化立即生效 | 聚焦生命周期和偏好测试；真实 Electron 验证进入任务、返回空态、输入不重启动画 |
| 完成检查 | 保持浅深色、页面布局及可访问性；装饰性图标不增加朗读或 live 通知；在已有实施记录追加实际结果 | 相关 Vitest、桌面构建与 lint；复用现有 Playwright 的布局检查，截取浅深色与最小窗口展示 |

采用最小组件封装播放状态，不把选择和生命周期散落在主页。优先使用浏览器已有动画能力，不增加动画库。实现前确认应用内资源方案可观察实际播放结束，不能仅用固定三秒计时器假定动画已经播放完。

## 4. 验收与交付

- 应用导航、内置 Agent 图标、页面图标及平台图标使用同一新 P 字形。
- 新建任务页每轮从十套中随机选择，并且不连续重复；不承诺一轮十次覆盖全部。
- 十套各完整播放三秒；任务页面没有后台轮播；减少动态效果时无动画或切换。
- 资源从应用产物加载，不依赖原型目录；输入、任务创建和现有导航行为不变。
- 从仓库根目录运行聚焦检查，再完成桌面构建与 lint：

```shell
npm --prefix src/app/desktop run test -- src/views/logo-animation.test.tsx
npm --prefix src/app/desktop run build
npm --prefix src/app/desktop run lint -- --ignore-pattern 'resources/local-host/**'
cd src/app/desktop
npx playwright test tests/desktop-layout.spec.ts --workers=1
```

源码 lint 沿用仓库已有的生成宿主目录排除规则，不修改第三方生成文件。复用已有 Electron Playwright 环境和临时数据目录，不要求真实模型或生产数据。Windows/Linux 安装包和 macOS 安装后的图标实机验证单列，不以 PNG 生成或本机构建代替。

## 5. 实施状态

- 2026-12-23：Owner 回复「这个范围实施」，应用资源与播放组件已按范围接入；文档审核字段保持不变。
- 29 项 Vitest（其中 Logo 11 项）、桌面构建、源码 lint 与两项 Electron 布局用例通过。真实 Electron 验证首轮自然结束后切换、十套单次三秒时长、候选选择、输入不重启、偏好变化及离开空态后的清理。
- 应用改动未提交、未推送；安装包与跨平台图标实机检查未执行，实际结果见[实施记录](../implementation-record.md)。
