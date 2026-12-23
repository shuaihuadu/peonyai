---
id: desktop-shared-loading
title: 公共 Loading 控件
document_type: task-brief
status: draft
authors:
  - name: GitHub Copilot
    role: agent
reviewers: []
created: 2026-12-23
updated: 2026-12-23
---

<!-- markdownlint-disable MD025 -->

# 公共 Loading 控件 · AI 任务简报

## 1. 目标与依据

- 目标：提供可跨页面使用的加载控件，每次出现随机选择十套 P 动画之一；加载结束立即移除。Owner 已回复「按这个范围实施」，本范围已完成，实际结果见[实施记录](../implementation-record.md#决策更新公共-loading-控件2026-12-23)。
- 范围和复用盘点见[实施范围](../scope.md#决策更新公共-loading-控件)。继承[需求](../../../01-requirements/requirements.md)、[桌面架构](../../../02-architecture/architecture.md#5-前端与桌面端架构)和[UI 规范](../../../03-detailed-design/detailed-design.md#6-桌面端-ui-规范)的双语、主题和进程边界，不改变请求协议或业务状态。
- 当前基线为 `f09215a`；复用[Logo 组件](../../../../src/app/desktop/src/views/logo-animation.tsx)、十套应用自有 SVG、现有加载文案和 Electron 布局测试。应用运行时不读取原型目录。

## 2. 控件设计

| 参数 | 约定 |
| --- | --- |
| `label: string` | 必填，传入调用方已有双语加载文案；控件不推断正在加载什么 |
| `size?: "sm" \| "md" \| "lg"` | 对应 32 / 64 / 96px，默认 `md`；任务侧栏及预览用 `sm`，列表加载用 `md` |
| `layout?: "inline" \| "center"` | 横排或垂直居中，默认 `center`；由所在区域约束宽度，不附带遮罩 |
| `showLabel?: boolean` | 默认显示；隐藏时仍向辅助技术提供 `label` |

Loading 自身不接收请求、进度或全局开关。调用方仅在加载分支挂载组件，完成、失败或取消后移除；不规定最短显示时间，不为了播完动画延迟结果。

每次挂载等概率抽取一套，在本次等待内以原三秒周期重复同一套；不每轮切换，不保存跨次历史。随机状态不随普通重渲染、输入、主题或语言变化重置。系统减少动态效果开启时停止动画、显示静态 P，恢复时继续本实例已选动画。

共享 `AnimatedLogo` 负责资源、播放和静态回退，区分固定动画重播与主页轮换。保留 `LogoAnimation` 的主页接口与装饰性语义，不复制两份资源和生命周期逻辑。SVG 内部 ID、路径/遮罩引用及相关样式引用按实例隔离，不能只修改根节点 ID。

Loading 使用单一 `role="status"` 和加载文案，SVG 装饰性隐藏；重播不重复创建状态节点。主区域是否 `aria-busy` 由调用方按实际请求状态负责，不把错误和空态标为忙碌。

## 3. 修改范围

- 允许新增共享基础控件 `src/app/desktop/src/components/ui/loading.tsx`、`animated-logo.tsx` 及各自聚焦 Vitest。十套 SVG 移至同目录 `logo-animations/`，不保留重复副本。
- 允许修改现有 `src/views/logo-animation.tsx`、`logo-animation.test.tsx`，保持主页包装组件和原轮换行为；更新 `scripts/generate-logo-assets.mjs` 的资源输出路径。
- 允许修改 `src/views/home-view.tsx` 的任务列表、成果列表及成果预览加载分支，`src/views/schedules-view.tsx` 的执行记录初次加载分支，以及 `src/styles/app.css` 的必要样式。
- 复用 `tests/desktop-layout.spec.ts` 验证接入和主页回归；必要时在同一测试文件增加受控响应的加载检查。不新增生产演示页面或专门的全局测试入口。
- 不做：按钮内部 Loading、Markdown 内部等待、流式回复状态、启动/断连提示、全局 Loading 管理、假进度、超时策略、加载延迟/最短时长、新设置及依赖库。不修改后端、存储、权限、IPC、安全配置或品牌静态资源。
- **编码前必读**：[AGENTS.md](../../../../AGENTS.md)、[项目指令](../../../../.github/copilot-instructions.md)、[实施细则](../../README.md)、[功能实施流程](../../../../.github/skills/feature-dev/SKILL.md)、[最小改动规范](../../../../.github/skills/karpathy-guidelines/SKILL.md)与[桌面规范](../../../../.github/instructions/desktop.instructions.md)。提取共享代码前核对当前工作区，保留用户改动和既有接口；新增路径先更新范围。

## 4. 实施步骤与验证

| 步骤 | 要求 | 验证 |
| --- | --- | --- |
| 共享动画 | 提取资源和播放逻辑；区分主页轮换与固定重播；每实例隔离 SVG 引用 | 先验证主页原有初选、三秒结束换套、输入不重启及卸载清理；再检查同套多实例互不影响 |
| 基础控件 | 固定三个尺寸；继承主题；加载文案由调用方提供；静态回退与状态语义完整 | 受控随机覆盖十套初选；验证普通重渲染不换套、周期结束仍为同套、卸载无后续回调及减少动态效果变化 |
| 四处接入 | 严格保留现有请求与分支优先级，只替换实际加载提示 | 受控未完成响应显示控件；成功、失败、空列表及取消/离开时移除；已有数据刷新不遮挡结果、不新增请求 |
| 交付 | 保留欢迎页轮换和已有布局；更新实施记录 | 构建、lint、相关 Vitest 与真实 Electron；中英文、浅深色、最小窗口及 125% 缩放检查 |

## 5. 验收与交付

- 一次加载固定重复一套动画，下一次加载重新随机；多个实例可以独立显示相同动画，路径和遮罩无串扰。
- 成功、失败、取消和卸载均由实际状态立即终止展示；没有多等三秒、全局遮罩、随机重置或额外请求。
- 普通重渲染及主题/语言切换不重置动画；减少动态效果时无动画，仍有可读的加载状态。
- 错误、空态和已有数据后台刷新保留原行为；新建任务页继续每轮换套，不报告为正在加载。

实施后从仓库根目录运行：

```shell
npm --prefix src/app/desktop test -- src/components/ui/loading.test.tsx src/components/ui/animated-logo.test.tsx src/views/logo-animation.test.tsx
npm --prefix src/app/desktop run build
npm --prefix src/app/desktop run lint -- --ignore-pattern 'resources/local-host/**'
cd src/app/desktop
npx playwright test tests/desktop-layout.spec.ts --workers=1
```

沿用现有 Electron 测试工具和独立数据目录，不使用真实模型或用户数据。测试必须确认动画实际播放、同套重播及即时移除，不能只验证 SSR 标记。记录实际通过项与未验证事项，不以构建替代跨平台实机验收。

## 6. 确认与实施状态

Owner 已确认复用十套 Logo 动画，每次出现随机选择、同次等待重复同一套，提供 32 / 64 / 96px，首批接入四处。共享控件、资源迁移、四处接入及欢迎页回归已完成；25 项聚焦 Vitest、三项真实 Electron 布局测试、桌面构建和源码 lint 通过。未提交、推送或重打安装包；未验收其他平台和真实模型。文档人工确认字段保持不变。
