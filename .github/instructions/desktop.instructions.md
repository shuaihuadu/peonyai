---
description: "编写、修改或评审 Peony AI 桌面端时使用：覆盖 Electron IPC、React、TypeScript、组件组织、主题、npm 与双语 UI。"
applyTo: "src/app/desktop/**/*"
---

# 桌面端规范

桌面端是 Electron + React + Vite + TypeScript 应用。以下规则适用于新增和修改的代码；按职责增量整理，不为对齐目录、行数或命名而移动既有模块或改写无关代码。

## 文件与职责

- 新的文件和目录使用 `kebab-case`；React 组件、类型和接口使用 `PascalCase`，接口不加 `I`；Hook 用 `useXxx`，模块级常量用 `UPPER_SNAKE_CASE`。组件或 Hook 文件名对应主要导出，例如 `task-history.tsx` 对应 `TaskHistory`。
- 一个文件默认只承担一项主要职责，只导出一个主要组件、Hook 或工具。可放紧密关联且不供外部使用的子组件、内部类型和常量；不要在 `index.ts` 汇集无关工具，也不要把多个并列页面塞进一个文件。
- `src/views/` 放页面及其专属组件和 Hook，同一功能内容增多时就近放在功能子目录；出现实际跨页面复用再提取。`src/components/` 放共享组件，其中基础控件归 `components/ui/`，共享业务组件按领域组织。CLI 管理的基础组件使用同一工具同步，业务定制放在包装层。
- 可复用 Hook、纯工具和共享类型放在 `src/shared/` 中相应能力目录，纯工具不依赖 React；模块内部类型留在模块内。后端客户端放在 `src/shared/network/`，全局状态放在 `src/stores/`，页面临时状态不进全局 store。不为了凑齐目录而创建空目录或提前抽象。
- 文件约 300 行时检查是否混合职责；新文件不超过 500 行。修改已有大文件时，将本次新增的独立职责拆出，不继续堆叠或为凑行数机械拆分。单个组件约 150 行 JSX 时按有明确职责的区域提取子组件；Hook 有两项无关职责就拆开。同一功能的类型定义集中超过约 30 个时，归到同目录的 `types.ts`。

## TypeScript

- 保持严格类型检查。公共组件的 props 和返回值、公共 Hook 的参数和返回值显式标注类型；不以 `any` 绕过检查，边界数据先用 `unknown`，用类型守卫或现有解析器收窄。
- 失败沿用模块既有的明确结果类型，或抛出有类型的错误并在调用边界处理；不使用 `any` 代替成功和失败的联合类型。不重复定义网络层已有的契约和错误类型。

## 组件与样式

- 遵循 Tailwind CSS v4 和 shadcn/ui 风格。基础控件先复用现有共享组件；缺少通用控件时补到共享基础组件目录，不在页面内重复实现。Markdown 渲染沿用 `streamdown`。
- 颜色、字体、间距、圆角、阴影优先使用 [主题变量](../../src/app/desktop/src/styles/app.css) 或 Tailwind 主题 token。业务组件不硬编码颜色，也不用无语义的尺寸魔数；需要新颜色时在主题层定义并检查浅色和深色，两种主题沿用同一语义 token。
- 固定 UI 文案放入 [resources.ts](../../src/app/desktop/src/shared/i18n/resources.ts)，同步维护 `zh-CN` 和 `en-US`，包括辅助技术可读的标签。跨页面操作优先复用 `common.*`；不翻译后端错误正文、模型输出、用户数据、Agent 内容或 ASR 内容。

## 进程与产品边界

- `electron/` 下的主进程负责窗口管理、系统托盘、原生菜单、自动更新、文件系统访问与跨锁屏连接保活。React 渲染进程运行在 Chromium 沙箱，不直接访问 Node.js 或文件系统，也不模拟这些原生能力。
- 主进程和渲染进程通过 IPC 通信，由 preload 通过 `contextBridge` 暴露明确、必要的接口。保持 `contextIsolation: true`、`nodeIntegration: false`、`sandbox: true`；不暴露通用 IPC 调用口。
- 功能模块使用 `src/shared/network/` 调用后端，不绕过共享网络层；不要在本地缓存对话历史。
- 模型配置按 Provider 和认证方式展示适用字段，先校验输入，再通过现有后端或 IPC 执行连接验证。凭据只用于首次录入和替换，读取时只展示配置状态或掩码，不回填明文；持久化交给主进程安全存储。
- 区分配置已保存、连接已验证和运行中生效，不用保存成功替代后两种结果。涉及任务权限或文件操作时，以宿主校验和审批结果为准，隐藏按钮不等于授权。

## 依赖与验证

- 固定使用 npm 和桌面端现有锁文件。CI 与可复现安装用 `npm ci`，添加依赖用 `npm install` 或 `npm install -D`。不换包管理器，不生成额外锁文件；发现其他锁文件先查来源，不擅自删除。不要用 `--force` 或 `--legacy-peer-deps` 掩盖依赖冲突。
- 新依赖先确认现有实现不能满足。图标优先用 `lucide-react`；样式和控件复用 Tailwind 与现有 shadcn 风格组件；复杂表单和校验确需新库时，再评估 `react-hook-form` / `zod`。是否已安装、脚本如何执行以 [桌面端包配置](../../src/app/desktop/package.json) 为准。
- 在桌面端目录运行现有脚本：`npm run dev` 开发，`npm run build` 做 TypeScript 构建检查及 Electron 打包前编译，`npm run lint` 检查源码，`npm test` 单次运行 Vitest。涉及用户流程、IPC、宿主启动或渲染边界时，运行 `npm run test:e2e` 或对应的聚焦 Electron 测试。按实际改动报告检查结果，不把单次构建当成所有验证都通过。
