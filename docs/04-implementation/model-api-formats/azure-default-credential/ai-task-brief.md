---
id: azure-default-credential
title: Azure 默认凭据
document_type: task-brief
status: draft
authors:
  - name: GitHub Copilot
    role: agent
reviewers: []
created: 2026-12-22
updated: 2026-12-22
---

# Azure 默认凭据 · AI 任务简报

## 1. 目标与依据

- **目标**：在桌面端新建 Azure 模型配置时默认选中 `DefaultAzureCredential`，不填写应用内的 API Key 或客户端密钥即可保存配置并测试连接。可改选其他认证方式，已有配置继续使用保存的选项。
- **依据与复用**：[实施范围](../scope.md#8-azure-默认凭据)、[模型配置需求](../../../01-requirements/requirements.md#31-首次使用与模型配置)、[架构](../../../02-architecture/architecture.md)、[详细设计](../../../03-detailed-design/detailed-design.md)及 [Azure Identity 凭据链](https://learn.microsoft.com/dotnet/azure/sdk/authentication/credential-chains)。

## 2. 修改范围

- **契约与后端**：`src/core/PeonyAI.Abstractions/Core/Models/ModelAuthenticationMethod.cs`；`src/core/PeonyAI/Models/` 内的认证策略和配置校验、`PeonyAIBuilderExtensions.cs` 的服务注册；现有模型连接服务及错误文案仅按新增方式需要调整。
- **桌面**：`src/app/desktop/src/views/settings-view.tsx` 的模型配置、`src/app/desktop/src/shared/network/host-client.ts` 和 `src/app/desktop/src/shared/i18n/resources.ts`。
- **验证与文档**：复用 `tests/PeonyAI.Tests/` 的模型、HTTP 与仓储测试，`src/app/desktop/tests/model-provider.spec.ts` 的 Electron 表单测试。更新现有模型架构、详细设计及实施验证记录。
- **不做**：不改协议、部署和现有认证选择，不自动切换旧配置，不增加 Azure SDK 依赖、认证登录界面、密钥存储或 IPC；首版不接受自定义代理或主权云端点。
- **编码前必读**：[项目总指令](../../../../AGENTS.md)、[Copilot 规则](../../../../.github/copilot-instructions.md)、[实施细则](../../README.md)、[karpathy-guidelines](../../../../.github/skills/karpathy-guidelines/SKILL.md)、[C# 规范](../../../../.github/instructions/csharp.instructions.md)、[.NET 测试规范](../../../../.github/instructions/dotnet-testing.instructions.md)和[桌面规范](../../../../.github/instructions/desktop.instructions.md)。新增变更路径前补读适用规范并更新本节。

## 3. 实施步骤与验证

| 步骤 | 实现要求 | 验证 |
| --- | --- | --- |
| 契约与校验 | 增补 `DefaultAzureCredential` 枚举值，不重排或重命名已有值。仅接受无路径、无凭据的 HTTPS Azure 资源根地址，首版采用 `openai.azure.com`、`cognitiveservices.azure.com`、`services.ai.azure.com` 的资源子域名。不接受配置内的租户、客户端或订阅字段；不授权给自定义代理。 | 先跑 `DefaultAzureCredential` 聚焦回归，证明现有代码不接受该选择。新增后验证合法资源地址成功处理，拒绝非 Azure、伪装域名和不适用字段；使用临时 SQLite 验证新增值及已有配置的保存和重读、三种 EF 模型均无需迁移。 |
| 凭据策略 | 复用已引入的 `Azure.Identity`，让 SDK 解析实际身份，不主动开启交互式登录。沿用令牌范围、刷新和连接测试；不可用时提供本地化提示，不泄漏令牌或凭据来源细节，不退回 API Key。 | 受控凭据验证请求使用现有令牌认证路径；验证无可用凭据的错误和旧 Azure CLI 行为。真实 Azure 连接仅在 Owner 已配置端点和权限时验证。 |
| 设置界面 | 新建配置选 Azure 时预选「Azure 默认凭据 / Azure default credential」。使用该方式时不展示或提交密钥及身份输入；切换时按现有规则清除旧秘密、失效缓存。 | Electron 验证默认选中、字段隐藏、保存与重开、测试连接的反馈以及切回 CLI 后恢复相应表单；检查双语。 |

## 4. 验收与交付

```shell
dotnet test --project tests/PeonyAI.Tests/PeonyAI.Tests.csproj --filter 'FullyQualifiedName~DefaultAzureCredential'
dotnet build PeonyAI.slnx --configuration Release
npm --prefix src/app/desktop run lint -- --ignore-pattern 'resources/local-host/**'
npm --prefix src/app/desktop run test
npm --prefix src/app/desktop run test:e2e -- model-provider.spec.ts --grep 'model providers and default agent'
```

不使用真实凭据跑自动化，不修改当前开发版的配置或数据库。完成后区分「配置已保存」和「Azure 连接已验证」，记录真实验证范围。

## 5. 风险与待确认项

- 自动方式实际选到的身份不一定是 CLI 当前账号。要求固定使用 CLI 时保留「Azure CLI」选项。
- 新值不会影响旧记录，但旧版宿主不认识它。回退前应在新版切回旧认证方式，必要时重新配置旧认证的密钥。
- 仅 Azure 公有云官方资源域名支持自动凭据。桌面端的默认选择不改变 HTTP 请求省略认证方式时的现有契约。
