# Peony AI 开发与分支工作流

本文档说明 Peony AI 的日常开发、提交验证与发布流程。仓库采用轻量化双分支模型：`dev` 为**默认开发分支**（可直接开发与推送），`main` 为**受保护的稳定与发布分支**（必须通过 Pull Request 合入）。

## 1. 分支模型

```mermaid
flowchart LR
    Dev["dev (默认开发分支)"] -->|发布 Pull Request / Merge commit| Main["main (受保护发布分支)"]
    Main -->|Desktop 相关变更| Release[GitHub prerelease]
```

| 分支       | 用途                              | 是否允许直接开发 / 推送 | 合并方式                                                     |
| ---------- | --------------------------------- | ----------------------- | ------------------------------------------------------------ |
| `dev`      | 默认分支，日常开发与集成          | 是                      | 直接提交与推送（多人协作或大型实验性改动也可按需开临时分支） |
| `main`     | 稳定与发布分支（受 ruleset 保护） | 否                      | `dev -> main` 发布 PR 使用 Merge commit                      |
| `hotfix/*` | 紧急生产修复（按需）              | 是                      | PR 到 `main`，合并后同步回 `dev`                             |

`main` 受 GitHub ruleset 保护：禁止删除和强制推送，修改必须通过 Pull Request，并要求 `encoding-check` 成功与 Review 对话全部解决。`dev` 不设保护，便于单人快速迭代。

## 2. 日常开发（在 `dev` 分支）

开始开发前，确保处于最新 `dev`：

```bash
git switch dev
git pull --ff-only origin dev
```

日常改动可直接在 `dev` 上开发、验证、提交并推送。如涉及大型探索性实验或多人协作，也可自行从 `dev` 创建短生命周期分支并在完成后合并回 `dev`。

不要直接在 `main` 上开发或尝试强制推送。

## 3. 开发与本地验证

开发期间经常检查工作区：

```bash
git status
git diff
```

提交前运行与改动范围匹配的构建和测试。常见命令如下：

```bash
# 完整 .NET 构建
dotnet build PeonyAI.slnx

# 指定 .NET 测试项目
dotnet test tests/<TestProject>/<TestProject>.csproj

# Desktop 构建
npm --prefix src/app/desktop ci
npm --prefix src/app/desktop run build

# 检查 diff 中的空白错误
git diff --check
```

C# 代码修改后必须运行对应的 `dotnet build`。新增或修改行为时，应增加并运行覆盖该行为的测试。不要为了让当前 PR 通过而顺手修复无关问题；发现无关缺陷时另开 Issue 或分支。

## 4. 提交变更

只暂存本次改动涉及的文件：

```bash
git add path/to/file1 path/to/file2
git diff --cached
git commit -m "feat: add agent management"
```

推荐使用 Conventional Commits 风格：

| 前缀       | 用途                 | 示例                                 |
| ---------- | -------------------- | ------------------------------------ |
| `feat`     | 新功能               | `feat: add agent management`         |
| `fix`      | 缺陷修复             | `fix: preserve conversation title`   |
| `refactor` | 重构                 | `refactor: simplify model registry`  |
| `test`     | 测试                 | `test: cover agent deletion`         |
| `docs`     | 文档                 | `docs: describe local development`   |
| `ci`       | GitHub Actions 和 CI | `ci: validate desktop pull requests` |
| `chore`    | 依赖或工程维护       | `chore: update Electron`             |

提交标题应描述结果，而不是使用“update files”一类模糊表述。提交前确认没有密钥、Token、密码、本地配置或生成产物被意外暂存。

所有提交都必须使用 Conventional Commits 标题。是否要求提交正文包含 `Design` / `Tests` / `Verify` / `Docs` / `Risk` / `Task` 六字段，按改动性质判断：

- **强制六字段**：存在正式任务简报、关联设计或测试编号，或者改动涉及产品代码、测试代码、架构/详细设计与数据库结构；
- **可省略六字段**：没有正式追溯要求的轻量 `docs` / `chore` 变更，且不包含产品代码、测试代码、架构/详细设计或数据库结构改动；
- **混合改动从严处理**：只要同一提交包含任一强制场景，整个提交必须提供六字段，不得通过使用 `docs` / `chore` 前缀规避追溯要求。

可省略六字段不等于免除说明责任：PR 描述仍必须写明改动目的、验证结果、文档影响与风险。无法明确分类时按强制六字段处理。

需要六字段时，提交正文示例：

```text
feat: add agent management

Design: HD-015
Tests: TC-AGENT-001, TC-AGENT-002
Verify: dotnet test tests/PeonyAI.Core.Tests/PeonyAI.Core.Tests.csproj
Docs: no change
Risk: agent authorization path changed
Task: TASK-042
```

## 5. 从 `dev` 发布到 `main`

当 `dev` 上的一组功能完成验证需要发布时，创建 `dev -> main` 发布 PR：

```bash
gh pr create \
  --base main \
  --head dev \
  --title "release: promote dev to main" \
  --body "将 dev 中已完成验证的改动发布到 main。"
```

等待 required checks（`encoding-check`；涉及 Desktop 时确认三平台构建通过）成功后，使用 **Create a merge commit** 合入 `main`，保留清晰的发布记录。

### 5.1 CI/CD 触发规则

| 操作                          | `encoding-check` | `backend-check` | Desktop 构建 / 发布                                                               | GitHub Pages             |
| ----------------------------- | ---------------- | --------------- | --------------------------------------------------------------------------------- | ------------------------ |
| 直接 push 到 `dev`            | 不触发           | 路径匹配时运行  | 不触发                                                                            | 不触发                   |
| 创建或更新目标为 `main` 的 PR | 必定运行         | 路径匹配时运行  | 仅改动 `src/app/desktop/**` 或 Desktop workflow 自身时构建三平台 Artifact；不发布 | 不触发                   |
| PR 合入 `main`                | 必定运行         | 不触发          | 路径匹配时构建并创建 GitHub prerelease                                            | 路径匹配时构建并部署站点 |

目标为 `dev` 的 PR 也按路径触发 [`backend-check`](.github/workflows/backend-check.yml)。它在 Windows runner 上执行 Release 全解构建和后端测试，不执行发布，也不属于当前分支保护的必需检查。

### 5.2 发布后同步 `dev`

`dev -> main` 合并后，可直接将 `origin/main` 同步回本地 `dev` 并推送：

```bash
git switch dev
git merge origin/main
git push origin dev
```

## 6. 紧急修复

只有需要绕过 `dev` 常规发布节奏的紧急问题才使用 `hotfix/*`：从最新 `main` 创建分支，PR 到 `main` 合入后，再将 `origin/main` 合并回 `dev`。

## 7. 禁止事项

- 不直接在 `main` 上开发或 push；
- 不对 `main` 使用 force push；
- 不绕过失败的 required checks；
- 不提交密钥、Token、密码、`.env` 私密内容或本地 User Secrets。
- 不为通过当前 PR 而修改无关代码或测试；
- 不在没有同步回 `dev` 的情况下结束 hotfix 流程。

## 13. AI 工具执行约束

仓库内的 AI 工具同样必须遵守本文档，不得因为自动化执行而绕过分支保护：

- [`AGENTS.md`](AGENTS.md) 保存跨 AI 工具通用的分支边界；
- [`.github/copilot-instructions.md`](.github/copilot-instructions.md) 要求默认 Copilot 在首次编辑前检查并切换到合规短分支；
- 在 `main` 或 `dev` 上不得直接开始开发；先按第 2 节切换到合适的短生命周期分支。
- 创建或评审 PR 时，按第 1 节核对 Head / Base 分支流向。

完整流程只在本文档维护。其他 instructions 和 agent 文件只保留必要门禁与本文档链接，禁止复制整套流程，避免多份规则随时间产生冲突。任何 AI 工具都不得临时关闭 ruleset、绕过 required checks、强推受保护分支或替 Owner 降低保护强度。

## 14. 快速检查清单

开始开发：

- [ ] 已切换并更新 `dev`；
- [ ] 已从 `dev` 创建语义清晰的短生命周期分支；
- [ ] 工作区不包含其他任务的遗留修改。

创建 PR 前：

- [ ] 改动范围单一且可审查；
- [ ] 已运行对应构建和测试；
- [ ] `git diff --check` 成功；
- [ ] 没有提交密钥、生成物或本地配置；
- [ ] PR 目标分支正确：常规开发为 `dev`，紧急修复才是 `main`。

合并前：

- [ ] required checks 全部成功；
- [ ] Review 对话全部解决；
- [ ] PR 分支已基于最新目标分支；
- [ ] 功能 PR 使用 Squash merge；
- [ ] `dev -> main` 发布 PR 使用 Merge commit。
