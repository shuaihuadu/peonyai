---
id: REQ-peonyai-desktop-agent
stage: H1
status: draft
authors:
  - name: GitHub Copilot
    role: agent
reviewers: []
created: 2026-12-05
updated: 2026-12-06
upstream: []
downstream:
  - architecture-peonyai-desktop-agent
  - detailed-design-peonyai-desktop-agent
---

# Peony AI · 需求说明

> 本文档定义 Peony AI 桌面 Agent 应用的产品定位、核心需求与边界。`status` 与 `reviewers` 字段由 Owner 人工确认，AI 不代签。

## 1. 产品定位

Peony AI 是一款跨平台桌面 **AI Agent 应用**（支持 **Windows、Linux、macOS**），帮助用户围绕本机文件、文档、表格、脚本与信息检索高效完成日常任务。

Peony AI 默认基于 **Microsoft Agent Framework（MAF）** 实现的内置的 **Peony Agent**，同时支持用户自定义专属 Agent，并可按需切换使用 **Codex、Claude Code、GitHub Copilot、Pi Agent、Google Antigravity** 等多种外部 Agent 运行时。

## 2. 核心需求清单

| ID | 模块 | 需求说明 |
| --- | --- | --- |
| REQ-001 | 跨平台桌面应用 | 提供桌面端安装包，支持 **Windows、Linux、macOS**，安装后即可直接使用 |
| REQ-002 | 默认内置 Peony Agent | 默认采用 **Microsoft Agent Framework（MAF）** 实现内置 **Peony Agent**，支持对话交互、自主规划、工具调用、流式输出与人机确认 |
| REQ-003 | 多 Agent 与外部运行时支持 | 支持使用多种 Agent：内置 **Peony Agent**、用户在应用内创建的**自定义 Agent**，以及 **Codex、Claude Code、GitHub Copilot、Pi Agent、Google Antigravity** 等外部 Agent 运行时（按插件/适配器模式扩展） |
| REQ-004 | 多模型 Provider 接入 | 支持接入多种模型 Provider，覆盖 **OpenAI Chat Completion**、**Claude Messages（Anthropic）** 以及 **OpenAI Chat Completion 兼容接口**（如 Azure OpenAI、Ollama、DeepSeek 等）；API Key 经系统安全存储加密保存 |
| REQ-005 | 任务与文件夹协作 | 支持选择或切换本机文件夹、引用指定文件、并行推进多个任务、随时取消与继续追问；任务历史与状态保存在本地 |
| REQ-006 | 协作模式与文件安全 | 支持「仅分析建议 / 修改前询问 / 直接代办」三档协作模式；高风险操作与越界访问需用户确认；修改或删除文件前自动留存备份，支持单文件与整任务一键恢复 |
| REQ-007 | 定时任务 | 支持创建、编辑、启停、手动触发与删除定时任务（按日/工作日/周/月等频率），指定目标 Agent、文件夹与执行说明，并记录历史执行结果 |
| REQ-008 | 本机 Skills 支持 | 支持扫描并加载本机 `SKILL.md` 技能，支持配置多个本地技能目录路径，支持按需开关与重新扫描 |
| REQ-009 | 本机 MCP 支持 | 支持接入标准 MCP（Model Context Protocol）服务，兼容本地进程（Stdio）与远程地址（HTTP / SSE），支持测试连接、查看已发现工具与启停管理 |
| REQ-010 | 系统内置 Tools | 保留系统内置工具注册与开关管理框架，具体内置工具作为后续迭代持续开发与扩展 |
| REQ-011 | 本地用户信息（无登录） | 当前版本不设计账号登录、注册或鉴权流程，但支持本地保存与维护用户信息（称呼、角色/岗位、沟通偏好、背景说明，并支持多身份切换），用于个性化 Agent 协作 |
| REQ-012 | 应用界面与交互 | 左侧固定一级图标导航（主页 / 技能和工具 / 定时任务 / 设置，底部提供语言切换、深浅主题切换与用户头像），主页提供可收起任务列表、主对话区与按需展开的成果/文件改动抽屉；支持 `zh-CN` / `en-US` 双语与浅/深色主题 |

## 3. 核心使用场景

### 3.1 首次使用与模型配置

1. 用户安装并打开 Peony AI，无需登录账号。
2. 在「设置 → 个人资料」完善本机用户信息（称呼、角色、沟通偏好）。
3. 在「设置 → 模型与密钥」配置至少一个模型 Provider（OpenAI Chat Completion / Claude Messages / 兼容接口），或直接选择本机已安装的外部 Agent 运行时（Codex / Claude Code / GitHub Copilot / Pi Agent / Google Antigravity）。

### 3.2 多 Agent 任务执行与文件确认

1. 在主页新建任务，选择目标文件夹、引用文件、选择要使用的 Agent（Peony、自定义 Agent 或外部运行时）以及协作模式。
2. Agent 以流式方式返回思考步骤与正文；涉及高风险修改或脚本执行时暂停并弹出内联确认卡片（允许执行 / 本次任务都允许 / 先不执行）。
3. 任务产生的文档、表格与文件改动可在右侧按需展开的抽屉中预览，支持用默认应用打开或一键恢复原文件。

### 3.3 自定义 Agent

1. 在「设置 → 智能体」中通过双栏设计工坊（表单 + 实时预览）创建专属 Agent，配置名称、简介、配色、所用模型、系统指令与启用技能。
2. 创建后立即出现在主页和定时任务的 Agent 选择列表中。

### 3.4 Skills、MCP 与内置 Tools 管理

1. 在「技能和工具」中通过二级菜单统一管理：
   - **技能列表**：查看与开关已加载的本机技能。
   - **技能目录**：管理一个或多个本机 Skill 文件夹路径并重新扫描。
   - **常用工具**：管理系统内置 Tools 的启用状态。
   - **MCP 服务**：添加、测试、启停或移除本机/远程 MCP 服务。
   - **外部连接**：按需扩展外部应用连接能力。

### 3.5 定时任务

1. 在「定时任务」中按「全部计划 / 运行中 / 已暂停 / 执行记录」分类管理，支持新建计划、立即运行、启停、删除与查看历史产出摘要。

## 4. 明确不做（当前范围外）

- 账号登录、注册、找回密码与多用户 RBAC 权限体系
- 云端多租户服务端部署与集群编排
- 应用内嵌离线大模型推理引擎（本地模型通过兼容接口如 Ollama 接入）

## 5. 非功能需求（NFR）

| ID | 类别 | 要求 |
| --- | --- | --- |
| NFR-001 | 跨平台支持 | 支持 Windows（x64）、Linux（x64，提供 `.AppImage` / `.deb` / `.rpm`）与 macOS（arm64 / x64） |
| NFR-002 | 数据与凭据安全 | 任务记录、用户信息与文件备份保存在本机用户目录；API Key 仅保存在操作系统安全存储中，不落明文配置 |
| NFR-003 | 进程与资源安全 | 内嵌本地服务仅监听 `127.0.0.1` 随机端口并校验一次性启动 Token；应用退出时回收所有子进程（含外部 Agent 与 MCP 进程） |
| NFR-004 | 语言与外观 | 固定 UI 文案支持简体中文（`zh-CN`）与英文（`en-US`）切换，支持浅色与深色模式 |

## 6. 交互原型参考

交互原型位于 [prototypes/peonyai-workbench/](../../prototypes/peonyai-workbench/index.html)。

## 7. 决策记录（已确认 OQ）

- **OQ-001（已确认 2026-12-07）**：系统内置 Tools 保留注册、管理与开关扩展框架，具体内置工具按未来迭代逐步开发，不在首期写死固定清单。
- **OQ-002（已确认 2026-12-07）**：Linux 发行格式同时支持 `.AppImage`、`.deb` 与 `.rpm`。
