---
id: REQ-peonyai-local-workbench
stage: H1
status: draft
authors:
  - name: GitHub Copilot
    role: agent
reviewers: []
created: 2026-12-05
updated: 2026-12-05
upstream: []
downstream:
  - architecture-peonyai-local-workbench
  - detailed-design-peonyai-local-workbench
---

# Peony AI · 需求说明（v2 本地工作台）

> 本文件是 Peony AI 面向本地桌面知识工作台重构后的需求说明。`status` 与 `reviewers` 字段由 Owner 人工确认，AI 不代签。

## 1. 项目定位

Peony AI 是一款**本地桌面优先、零 Docker 依赖、安装即用**的通用知识工作智能体工作台（类似 Codex App / Claude Code Desktop 的任务体验，但面向文档、表格、脚本与调研等通用知识工作）。

用户下载安装包安装后即可直接使用，无需配置数据库、容器或服务端环境。核心工作方式从“配置聊天机器人”升级为“**绑定本地工作区目录 → 派发自主任务 → 审批关键操作 → 审阅并回滚产物**”。

## 2. 目标用户与使用场景

- **目标用户**：个人知识工作者、独立开发者、OPC（One Person Company），日常处理文档编写、表格分析、自动化脚本与信息调研。
- **使用形态**：单机免登录，本地数据保存在用户目录；支持在内置默认 Agent 与本机已安装的外部 Agent Runtime（Codex、Claude Code、GitHub Copilot 等）之间按需切换。

## 3. 核心场景

### 3.1 场景 S1：开箱即用（OOBE）

1. 用户安装并启动 Peony AI 桌面客户端，无需登录账号、无需启动 Docker。
2. 首次启动时，用户配置至少一个模型提供方（API Key 或本地 Ollama），或直接选用本机已安装的外部 Runtime（如 Claude Code / Codex / GitHub Copilot）。
3. 用户通过系统目录选择器绑定一个本地工作文件夹，立即进入任务工作台。

### 3.2 场景 S2：工作区任务派发与自主执行

1. 用户在当前工作区下新建任务，输入目标（例如“整理本目录所有销售 CSV 并生成季度汇总 Excel 与分析报告”），并可通过 `@文件` / `@目录` 引用上下文。
2. Agent 生成结构化执行计划（Plan），按步骤读取文件、检索资料、编写文档/表格或运行脚本。
3. 执行过程以流式事件展示：文本回复、计划进度、工具调用卡片、命令日志实时可见。
4. 用户可同时开启多个任务线程并行推进，切换或重启应用后任务历史与状态完整保留。

### 3.3 场景 S3：权限控制与人机协同审批

1. 用户为任务选择执行权限模式：
   - **只读规划（Plan）**：仅允许读取文件与调研分析，禁止写入文件和执行有副作用的命令。
   - **工作区编辑（Auto-Edit）**：允许在当前工作区目录内读写文件；执行命令、删除文件或访问工作区外路径需用户审批。
   - **全自动（Full-Auto）**：工作区内读写与脚本执行自动放行，仅工作区越界操作需审批。
2. 当 Agent 触发需审批操作时，任务暂停并在执行流中弹出结构化审批卡片，支持“允许一次 / 本次任务允许 / 拒绝”。

### 3.4 场景 S4：产物预览与一键回滚（Checkpoint）

1. 任务开始修改或删除文件前，系统自动为受影响文件生成本地快照（Checkpoint），不要求工作区必须是 Git 仓库。
2. 右侧面板集中展示本次任务生成的产物（Markdown、表格、图表、PDF、HTML 等）与文件变更列表（新增 / 修改 / 删除）。
3. 用户可在应用内直接预览产物、查看文本差异、用系统默认软件打开文件，或一键回滚本次任务的全部或单文件变更。

### 3.5 场景 S5：切换 Agent Runtime

1. 系统自动探测本机可用的 Agent Runtime：内置 **Peony MAF**（默认）、**Codex**、**Claude Code**、**GitHub Copilot** 及后续扩展 Runtime。
2. 用户可在侧边栏或任务创建时切换 Runtime，状态指示灯显示每个 Runtime 的可用性与缺失提示。
3. 无论切换哪个 Runtime，工作区绑定、任务历史、输出流与产物检查器保持统一交互体验。

## 4. 功能范围

### 4.1 必做功能（v2 MVP）

| ID | 功能模块 | 需求说明 |
| --- | --- | --- |
| REQ-001 | 零依赖安装与启动 | 提供单安装包（macOS arm64/x64、Windows x64），内嵌 .NET 11 宿主，安装即用，零 Docker / 外部数据库依赖 |
| REQ-002 | 工作区管理 | 支持绑定、切换、移除多个本机目录；支持系统原生目录选择弹窗；严格限定默认访问边界 |
| REQ-003 | 多任务线程与持久化 | 支持在工作区下创建、查看、恢复、取消、删除任务；会话消息、事件流与状态持久化至本地 SQLite |
| REQ-004 | 多 Runtime 切换 | 默认内置 Microsoft Agent Framework（MAF）Runtime，支持可插拔接入 Codex、Claude Code、GitHub Copilot 等外部 Runtime |
| REQ-005 | 直连模型配置 | 支持配置 OpenAI、Anthropic、Azure OpenAI、Ollama 及 OpenAI 兼容端点；凭据经操作系统安全存储加密保存 |
| REQ-006 | 通用知识工作工具集 | 内置工作区文件读写/搜索、办公文档与表格处理（Markdown/CSV/XLSX/DOCX/PDF）、受控脚本执行、联网调研工具 |
| REQ-007 | 权限与审批机制 | 支持只读规划 / 工作区编辑 / 全自动三档权限；高风险操作与越界访问强制挂起审批 |
| REQ-008 | 快照与回滚 | 非 Git 目录自动生成文件级 Checkpoint，支持任务级与文件级一键回滚；Git 目录额外展示 Diff |
| REQ-009 | 三栏任务工作台 UI | 重新设计为“左侧工作区与任务 + 中间执行流与审批 + 右侧产物与变更预览”的现代桌面工作台 |
| REQ-010 | Skills 与 MCP 扩展 | 支持加载 `SKILL.md`（含受控执行 `scripts/`）及本地 MCP Server，扩展外部工具与专业文档工作流 |

### 4.2 明确不做（v2 非目标）

- 多用户账号体系、RBAC 权限、自助注册/密码找回、自动锁屏解锁流程
- 强制 Docker / PostgreSQL / SQL Server / Redis / Qdrant / LiteLLM 容器编排
- 云端多租户部署、K8s / Helm / Aspire 生产集群托管（后续如有团队版需求另行扩展）
- 客户端离线大模型推理引擎内嵌（本地模型通过 Ollama 等外部服务接入）

## 5. 非功能需求（NFR）

| ID | 类别 | 要求 |
| --- | --- | --- |
| NFR-001 | 本地优先与数据安全 | 所有工作区数据、SQLite 数据库与 Checkpoint 仅存本机；API Key 仅存系统钥匙串/凭据管理器，不落明文配置 |
| NFR-002 | 进程隔离与安全 | 内嵌本地服务仅监听 `127.0.0.1` 随机端口并校验一次性启动 Token；Electron 保持 `contextIsolation: true`、`nodeIntegration: false`、`sandbox: true` |
| NFR-003 | 启动与稳定性 | 客户端冷启动到工作台可交互目标 ≤ 3 秒；应用退出时必须回收内嵌宿主与外部 CLI 子进程，避免僵尸进程 |
| NFR-004 | 平台矩阵 | 支持 macOS（Apple Silicon 优先，兼顾 Intel）与 Windows 11 x64 |
| NFR-005 | 界面语言 | 桌面端固定 UI 文案支持简体中文（`zh-CN`）与英文（`en-US`）切换 |

## 6. 待 Owner 确认事项

- **OQ-001**：默认内置的办公文档处理能力优先通过 `.NET` 原生库（OpenXML / ClosedXML / PdfPig）提供工具，还是优先通过受控 Python 脚本（配合 Skills）执行，或两者结合？
- **OQ-002**：v2 MVP 首期是否要求内置“网页预览 / 浏览器自动化”面板，还是先聚焦文档、表格、Markdown 与 Diff 预览？
- **OQ-003**：后续是否仍需保留面向团队的远程 Server 模式规划，还是完全专注个人/OPC 单机桌面版？
