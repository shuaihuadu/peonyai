---
id: model-api-formats
title: 模型 API 格式与统一客户端
document_type: scope
authors:
  - name: GitHub Copilot
    role: agent
created: 2026-12-14
updated: 2026-12-14
---

<!-- markdownlint-disable MD025 -->

# 模型 API 格式与统一客户端 · 实施范围

## 1. 目标与依据

- 目标：四种 API 格式均可创建供 MAF Agent 使用的 `Microsoft.Extensions.AI.IChatClient`，服务平台与认证方式不再混入格式枚举。
- 依据：[需求说明](../../01-requirements/requirements.md)、[架构设计](../../02-architecture/architecture.md)、[详细设计](../../03-detailed-design/detailed-design.md)及 Owner 本轮确认。
- Owner 已确认：同时实现四种格式；增加独立服务类型字段。最新要求明确本系统为全新开发，不考虑旧数据兼容，允许删除并重建全部 EF 迁移，覆盖此前保留旧模型配置的要求。
- Owner 最新要求：协议与认证分别使用策略，通过端点规则与 SDK 适配组合；云平台不决定协议，模型名称不决定认证。此前 Azure 与 OpenAI 专用构造组件绑定的方案不再采用。
- Owner 已确认实施范围并授权开始编码；实际实现、验证结果与缺口见第 7 节。人工状态与评审字段仍由 Owner 填写，不以自动测试替代人工验收。

## 2. 实施前基线与复用

| 路径 / 符号                                                    | 当前能力                               | 复用或调整方式                                           |
| -------------------------------------------------------------- | -------------------------------------- | -------------------------------------------------------- |
| `src/core/PeonyAI.Abstractions/Core/Models/ModelApiFormat.cs`  | Owner 已定义四种格式                   | 保留成员名称，完成调用方同步                             |
| `IChatClientProvider`                                          | 构建、缓存失效及连接错误映射           | 公共契约收敛为格式标识与客户端创建                       |
| `src/core/PeonyAI/Models/ChatClientFactory.cs`                 | 策略选择、凭据读取、模型覆盖、连接测试 | 复用编排，移除协议布尔开关，支持格式与服务类型的组合校验 |
| `OpenAIChatClientProvider`、`ClaudeMessagesChatClientProvider` | SDK 到 IChatClient 的适配              | 复用现有 SDK，按格式明确选择协议                         |
| `AzureOpenAIChatClientProvider`                                | 三种认证、客户端缓存、租户校验         | 保留安全规则及凭据轮换；服务身份独立于 API 格式          |
| `ModelProviderService`、`IModelSecretStore`                    | 配置管理及运行时凭据                   | 复用，不改变安全存储链路                                 |
| `src/providers/persistence/`                                   | EF 实体、三种数据库迁移与 Migrator     | 统一字段语义，重建三个 Provider 的初始迁移               |
| `src/app/desktop/src/`                                         | 模型配置、网络类型与双语文案           | 同步格式与服务类型，保留现有设置布局                     |
| `tests/PeonyAI.Tests/PeonyMafAndModelsTests.cs`                | 协议路由、模型覆盖、Azure 凭据轮换     | 在现有测试中扩展四种格式及失败路径                       |

- 确需新增：Gemini 原生客户端适配；独立服务类型枚举；从当前模型生成的 EF 初始迁移。优先使用可验证的官方或现有兼容 SDK，不手写完整协议引擎。
- 偏差：架构正文的 OpenAI Chat Completions 描述与详细设计的 Responses 决策不一致；统一改为显式格式选择。

## 3. 范围

- 四种格式：`OpenAIChatCompletions`、`OpenAIResponses`、`AnthropicMessages`、`GeminiGenerateContent`。
- 四个独立维度：`ApiFormat` 表示协议，`EndpointType` 表示端点规则，`AuthenticationMethod` 表示显式认证，`DefaultModel` 表示模型或部署；`BaseUrl` 继续表示实际端点地址。
- 端点规则建议为 `ModelEndpointType`，覆盖 `Custom`、`OpenAI`、`Anthropic`、`Google`、`Azure`。它们提供默认地址、路由、认证参数及支持组合，不按模型名称分派，不采用 Standard / AzureOpenAI 二分。
- 本轮认证为 `None`、`ApiKey`、`AzureCli`、`ClientSecret`。无认证明确表达，不通过伪造 API Key 表示；官方端点缺少必要凭据时拒绝创建。
- Azure 可与实际端点支持的协议组合，不只允许 Responses。对 Chat Completions、Responses 与 Messages 分别验证路由及认证；Azure Gemini 本轮不开放，除非实际端点和 SDK 证据支持。
- Claude、DeepSeek 等仅作为模型标识，不新增模型专用策略，不推断实际部署能力。
- 其他云厂商通过端点规则与独立认证实现扩展；本轮不预建未指定厂商的签名算法或配置字段。
- Provider 创建客户端；MAF Agent 继续负责工具、指令、会话与执行，不新增 Agent 工厂。
- 返回的客户端由调用者释放；内部缓存失效影响后续创建，不承诺撤销已开始的请求。保留 Azure 缓存与认证行为，不向公共 Provider 接口暴露缓存或测试文案。
- 不包含：新厂商目录、自动协议探测与回退、模型能力平台、凭据存储加固、其他外部 Agent 功能、安装器改动。

### 3.1. 设计模式与职责

采用桥接思想组合两组策略，简单工厂负责选择，SDK 适配负责落地；不引入抽象工厂、Provider 继承层次或独立 Agent 工厂。

```mermaid
flowchart TD
  Agent[MAF Agent] --> Factory[ChatClientFactory]
  Factory --> Protocol[DI 注册的 API 格式策略]
  Factory --> Authentication[DI 注册的认证策略]
  Factory --> Endpoint[解析端点规则及支持组合]
  Protocol --> Adapter[SDK 适配]
  Authentication --> Context[解析后的连接与认证上下文]
  Endpoint --> Context
  Context --> Adapter
  Adapter --> Client[IChatClient]
```

- `IChatClientProvider` 仅保留 `ApiFormat` 与 `CreateClient(connection, modelId)`。协议策略接收解析后的连接上下文，不接收裸 secret 后自行实现云认证，不暴露 useResponses、连接测试或缓存管理。
- 独立认证策略负责凭据获取、令牌刷新或请求签名。连接上下文只在进程内使用，不作为 HTTP DTO 或持久化实体，不将 SDK 类型泄漏到抽象层。
- 工厂通过连接解析器组合端点规则与认证，确定模型后选择协议策略；不实例化具体实现，不包含具体协议或云厂商分支。
- 内置策略仅在现有 DI 装配处注册；重复格式注册明确失败，未知格式明确失败。测试通过替换 DI 注册提供策略，不保留构造器自动创建内置策略及自定义策略静默覆盖两套行为。
- 端点规则决定基础地址、路径及认证参数，例如 Entra scope；API Key 放置位置由端点认证规则及 SDK 接入共同决定，不能假定所有服务使用相同 Header。
- SDK 适配将认证接入 credential、policy 或 transport。不能简化为一次性 Header 字典；令牌按需刷新，签名按请求和重试重新生成，每个请求只有一个有效认证入口。
- 协议策略只决定消息、工具和流式事件适配，不获取 Azure CLI 凭据，不按模型名称分支；端点规则拒绝未支持组合，不静默切换协议或凭据。
- 优先使用 SDK 已有的 `AsIChatClient`；仅在缺少 SDK 适配时实现必要的适配器，不再次包装已经统一的客户端。
- 连接测试与安全错误映射留在现有应用服务，配置保存与客户端创建复用同一校验规则；不得把已从 Provider 移除的职责重新集中到工厂。
- 凭据缓存归认证实现管理，SDK 客户端复用归适配实现管理；配置更新、删除和凭据轮换失效后续连接，保留租户校验且不修改默认订阅。
- 复用 AzureOpenAIChatClientProvider 的显式凭据与租户校验，提取为认证策略；复用 SDK、配置服务与安全存储，不保留平行 Azure 协议 Provider。

## 4. 当前数据模型与初始迁移

- 系统全新开发，不实现旧枚举转换、旧列名保留或旧版本回滚兼容。
- `ModelProviderEntity` 使用与领域模型一致的 `ApiFormat`、`EndpointType`、`AuthenticationMethod`；三者显式以字符串存储。
- 列名由命名约定生成：`api_format`、`endpoint_type`、`authentication_method`，不添加旧列名映射。
- 三个 Provider 各保留一个从当前模型生成的 `InitialWorkspace`；Migration、Designer 与 ModelSnapshot 通过 EF CLI 生成。
- 验证当前配置往返、初始建库、重复迁移不修改业务数据及三种 Provider 的模型一致性。
- 本轮只重建迁移源码，不删除本机数据库或安全存储。旧开发数据库不支持原地升级，需要在明确确认后另行重建。

## 5. 已确认边界

- Owner 已确认最新复用方案、ApiFormat / EndpointType / AuthenticationMethod 维度、两组策略实现边界及实施文档，并允许新 C# 文件沿用现有文件头。
- 本轮实现无认证、API Key 与现有两种 Entra 凭据来源；其他云签名认证仅验证扩展边界，不承诺未指定厂商的真实接入。
- Gemini 使用官方 `Google.GenAI` 2.5.0 及其 `AsIChatClient`，已验证真实 SDK 的 HTTP 编码与响应转换；不手写协议引擎或伪实现。

## 6. 完成条件

- 四种格式的实际 HTTP 路由、流式事件及工具往返经针对性测试验证；返回统一 IChatClient。
- 显式模型覆盖、Azure 三种认证、租户校验与凭据轮换不回归。
- 新增测试协议策略或认证策略并注册即可创建客户端，无需修改工厂；重复注册、未知策略与非法组合明确失败。
- 同一协议更换认证不改变消息和工具编码；同一认证可复用于支持的不同协议。验证令牌刷新、单次请求认证及凭据轮换。
- Azure Messages、Chat Completions 需实际 HTTP 路径与 SDK 认证测试；云端部署不可用时报告未验证，不将离线检查描述为云端接入成功。
- 当前模型字段与存储类型一致；三个 Provider 各有单个初始迁移，实际数据库验证如实记录。
- 前后端配置保存与重载一致，真实 Electron 路径验证；完成相关测试、全解决方案构建和桌面构建及 lint。

## 7. 决策更新

- 2026-12-14：Owner 确认采用策略模式、简单工厂与 SDK 适配；Azure 通过内部连接构造组件组合，协议与服务身份分离。本文记录设计决定，不代填人工评审字段；此前字段命名、服务支持范围与凭据要求的待确认项不因模式确认而自动通过。
- 2026-12-14：Owner 指出 Azure 可承载不同模型和协议，其他云有不同认证。新版撤销 Azure 绑定 OpenAI 和仅支持 Responses 的设计，改为协议策略与认证策略独立组合；最新文档待确认后编码。
- 2026-12-14：Owner 对更新后的范围选择“确认，开始编码”，并允许新增 C# 文件沿用现有版权文件头；此前待确认叙述作为历史保留，不代填人工评审字段。
- 2026-12-14，实施完成：四种协议策略使用官方 SDK，独立注册 None/API Key/Azure CLI/ClientSecret 认证；连接解析器负责地址与支持组合，工厂只选择协议并创建客户端，连接测试与错误脱敏归 ModelProviderService。协议、端点和地址变更保留已有秘密，身份变更清除秘密并失效认证缓存。桌面配置、HTTP 字段、三种 Provider 模型与增量迁移同步完成；架构和详细设计已同步。
- 2026-12-14：Owner 明确系统全新开发、不考虑旧数据兼容，允许全部迁移删除重建。三个 Provider 已改为单个 `InitialWorkspace`；实体、仓储与列名统一当前语义，三个模型配置枚举统一字符串存储，删除历史转换及有损回滚测试。其余 12 个实体和直接相关枚举字段未发现同类命名问题，未扩展为无关类型重构。以下早前验证记录保留为历史，不再作为旧数据兼容承诺。
- 本轮针对性验证：全解决方案 Release 构建通过；`EntityFrameworkRepositoryTests` 50 项及模型/真实 HTTP 回归 44 项全部通过，包含真实 SQLite 初始建库、配置往返、重复迁移、种子与独立进程。三个 Provider 的 EF CLI 均无待迁移模型变化；15 个本轮文件的 UTF-8 无 BOM/LF 检查通过。

### 7.1. 实际验证

- `dotnet build PeonyAI.slnx --configuration Release --no-restore --verbosity quiet`：通过。
- 52 个任务文件严格 UTF-8 解码、无 BOM 与 LF 行尾检查通过；发现的 7 个新增 C# 文件 CRLF 已使用限定文件的 `dotnet format whitespace` 修正，随后 Release 全解构建再次通过。`git diff --check` 通过，Owner 的既有无关修改未改动。
- `dotnet test --project tests/PeonyAI.Tests/PeonyAI.Tests.csproj --filter "FullyQualifiedName~PeonyMafAndModelsTests|FullyQualifiedName~EntityFrameworkRepositoryTests|FullyQualifiedName~WebApiIntegrationTests|FullyQualifiedName~ApiErrorCatalogTests" --no-restore`：98 项通过，0 失败、0 跳过。
- 后端覆盖四种真实 SDK 的路由、流式文本、工具调用及结果回传，独立策略注册与重复拒绝，认证刷新/重试/轮换，配置校验、模型覆盖和错误脱敏。HTTP 使用离线测试服务，不代表云端调用成功。
- SQLite 使用真实历史库升级、旧配置保留、Down/Up 往返与有损回滚拒绝；现有种子与 Migrator 进程测试通过。三种 Provider 的 `dotnet ef migrations has-pending-model-changes --project <Provider 项目> --context <WorkspaceContext> --configuration Release --no-build` 均提示无模型变化；工具 11.0.0 比 EF 运行时 11.0.1 低一个补丁版本，仅产生提示，未升级无关工具。
- `npm --prefix src/app/desktop run build`：通过；`npm --prefix src/app/desktop run test -- src/shared/network/host-client.test.ts`：15 项通过。
- `npm --prefix src/app/desktop run lint -- --ignore-pattern "resources/local-host/**"`：自有源码通过；排除发布资源中的第三方 SDK 产物，不修改 vendor 文件。
- `npm exec --prefix src/app/desktop -- playwright test -c src/app/desktop tests/model-provider.spec.ts --grep "model providers and default agent" --workers=1`：1 项真实 Electron 用例通过，覆盖七组协议/端点/认证配置的创建、编辑、重载、加密安全存储，以及 Responses 切换到 Chat Completions 后保留密钥；人工检查测试截图未见表单重叠。

### 7.2. 未验证事项

- 未使用真实云端凭据调用 OpenAI、Anthropic、Google 或 Azure，不声明某个 Claude/DeepSeek 部署可用；需 Owner 已有实际端点及授权后验证。
- PostgreSQL 与 SQL Server 已验证当前模型/初始迁移一致性及编译，但未连接真实服务器执行建库；SQLite 实际建库不能替代这两种服务器数据库验证。旧数据升级不在当前范围。
- 未执行全部不相关后端测试、跨平台安装包与完整 Electron 套件；未提交、推送或创建 PR。

## 8. Azure 默认凭据

在「设置 → 模型与密钥」新建模型配置并选择 Azure 时，默认选中「Azure 默认凭据」（`DefaultAzureCredential`），可以切换为其他认证方式。SDK 按自己的顺序尝试当前宿主环境可用的凭据；Azure CLI 只是其中一种。已有 Azure 配置继续使用保存的认证方式，非 Azure 默认选项和 HTTP 省略认证字段的行为不变。

| 可复用能力 | 处理方式 |
| --- | --- |
| [模型认证策略注册](../../../src/core/PeonyAI/PeonyAIBuilderExtensions.cs)和[现有 Azure CLI 策略](../../../src/core/PeonyAI/Models/AzureCliModelAuthenticationStrategy.cs) | 新增一个独立的 SDK 凭据策略，复用 `TokenModelAuthentication` 和现有请求认证，不改协议适配。 |
| [模型配置校验](../../../src/core/PeonyAI/Models/ChatClientFactory.cs)和[设置页](../../../src/app/desktop/src/views/settings-view.tsx) | 仅在 Azure 下展示新增选项，不传应用内的密钥、租户、客户端或订阅字段。后端独立校验端点和字段，复用测试连接及凭据失效流程。 |
| [认证方式持久化](../../../src/providers/persistence/PeonyAI.Persistence.EntityFrameworkCore/Configurations/ModelProviderConfiguration.cs) | 使用现有字符串列和新增枚举值，保留原字段及序号，不需要结构迁移。保存新值后，回退旧版前须先将对应配置切回旧版认识的认证方式。 |

只向支持的 Azure 公有云官方资源域名发送自动取得的令牌，不接入自定义代理、主权云或应用内登录。实施边界见[任务简报](azure-default-credential/ai-task-brief.md)。

### 8.1. 实施验证

- `dotnet build PeonyAI.slnx --configuration Release` 和 `dotnet test --project tests/PeonyAI.Tests/PeonyAI.Tests.csproj --configuration Release` 通过，167 项测试通过。覆盖官方端点和身份字段校验、三种协议的受控令牌请求、临时 SQLite 认证配置写入与重读，以及三种数据库的 EF 模型与迁移一致性。
- 桌面构建和 lint 通过，18 项 Vitest 通过。聚焦的真实 Electron 用例通过，覆盖新建 Azure 的默认选择、八组认证配置保存与重开、默认凭据不可用时的提示、双语选项及窄窗口深色布局。测试使用隔离宿主和临时数据库，不调用真实 Azure 或本机登录。
- 未验证实际 Azure 身份和部署权限，也未运行跨平台安装包验证。现有开发与安装版配置未迁移或重启。
