---
id: model-api-formats-client-adaptation
title: 四种模型 API 格式统一客户端适配
document_type: task-brief
authors:
  - name: GitHub Copilot
    role: agent
created: 2026-12-14
updated: 2026-12-14
---

<!-- markdownlint-disable MD025 -->

# 四种模型 API 格式 · AI 任务简报

## 1. 目标与依据

- 目标：完成 Owner 已改名的 ModelApiFormat，并以明确格式及服务身份创建 MAF 可用的 IChatClient。
- 依据：[实施范围](scope.md)及其中列出的需求、架构与详细设计。
- 复用清单与不做范围见实施范围；Owner 已确认范围并授权执行。
- 实施遵循范围文档第 3.1 节的两组策略、简单工厂与 SDK 适配，不再把 Azure 认证绑定 OpenAI 专用构造组件；已实现事实与验证结果见 [决策更新](scope.md#7-决策更新)，不代替人工验收。

## 2. 修改范围

- 抽象：`src/core/PeonyAI.Abstractions/Core/Models/` 中配置、格式与端点分类 ModelEndpointType；不将 SDK 凭据类型引入抽象层。
- 核心：`src/core/PeonyAI/Models/`、`Services/ModelProviderService.cs` 及直接使用配置或工厂的 Agent 调用方；新增 Gemini 适配，不新增平行工厂。
- 分层类型：四种协议策略放在现有 Models 目录，建议命名为 OpenAIChatCompletionsProvider、OpenAIResponsesProvider、AnthropicMessagesProvider、GeminiGenerateContentProvider；复用现有实现，不保留重复旧策略。
- 认证与连接解析放在核心 Models 目录：IModelAuthenticationStrategy、无认证/API Key/Azure CLI/客户端密钥实现、ModelConnectionResolver 与进程内 ModelConnectionContext。SDK 认证绑定在对应适配实现完成，不创建协议乘以厂商的组合类。
- 持久化：`src/providers/persistence/` 中模型实体、映射及 CLI 生成迁移；不修改已发布迁移的历史身份。
- API：模型配置绑定、错误描述及当前 DI 装配；不改变鉴权和本地监听边界。
- 桌面：模型配置界面、共享网络类型、双语文案与对应测试；不改 Electron 安全配置或密钥存储实现。
- 测试：复用 `tests/PeonyAI.Tests/` 现有模型、仓储、架构和真实 HTTP 测试；复用桌面模型配置测试。
- 文档：架构第 3.2 节、详细设计的模型配置与协议决策、本功能实施记录。
- 依赖文件仅在 Gemini 实现确需 SDK 时调整，先核对现有依赖与允许范围；不升级无关包。

## 3. 实施步骤与验证

### 3.1. 设计约束

- Provider 按 ApiFormat 标识策略并接收解析后的连接上下文，不接收裸 secret 自行认证；必要时将 Provider 移为核心内部契约，直接同步调用方，不向抽象层泄漏 SDK 类型。客户端仍由调用者释放。
- 复用现有 API DI 装配注册四种策略，工厂仅接收 `IEnumerable<IChatClientProvider>`，不创建内置实现、不使用具体格式 switch、不静默覆盖重复注册。
- 认证策略独立 DI 注册，连接解析器负责端点规则与认证组合，工厂不按厂商分支。认证不依赖模型名称，协议策略不获取 Azure CLI 凭据或实现云签名。
- 复用 Azure 显式认证、租户校验及失效逻辑；SDK 接入使用 credential/policy/transport，不用一次性 Header 字典替代刷新或签名，不重复认证。
- 将连接测试与安全错误映射移至现有 `ModelProviderService`，复用 SDK 的 IChatClient 适配及共同配置校验，保留取消传播和错误脱敏。
- 从当前负责客户端创建的实现开始小步调整，首次代码改动后立即运行最窄检查；不要先改全仓库枚举再寻找验证点。

### 3.2. 步骤与检查

| 步骤 | 实现要求与位置                                                                | 对应验证                                                                     |
| ---- | ----------------------------------------------------------------------------- | ---------------------------------------------------------------------------- |
| 1    | 同步格式枚举、精简 Provider 契约及现有实现；明确实际协议，不保留 useResponses | 最窄客户端路由检查及相关项目构建；首次实质代码编辑后立即验证                 |
| 2    | 独立服务身份与认证组合校验；保存与创建复用规则；保留缓存与安全错误转换        | 模型覆盖、非法组合、凭据轮换及 Azure 认证测试                                |
| 3    | 以 SDK 实现 Gemini 原生 IChatClient，包含流式和工具调用                       | 假 HTTP 服务验证真实请求与 SDK 转换，不仅断言对象创建                        |
| 4    | 统一实体字段与枚举存储，重建三个 Provider 的单个初始迁移                      | 当前配置往返、初始建库、重复迁移、三种 Provider 模型与迁移一致性             |
| 5    | 同步 API、桌面配置与所有直接调用方                                            | 真实 HTTP 保存重载；桌面构建、lint、相关 Vitest 与实际 Electron 模型配置测试 |
| 6    | 更新架构及实施记录，执行共享契约回归                                          | 全解决方案构建、相关后端回归；区分离线测试与真实服务测试                     |

## 4. 验收与交付

- 四种格式的请求路由、模型字段、流式输出与工具结果均有行为验证。
- 保留 Azure Responses 与三种认证；新的 Messages、Chat Completions 组合验证路由与 SDK 认证，不按模型名称猜测支持。不改变默认订阅、不自动选择凭据、不将密钥持久化到数据库。
- 无协议静默回退；未支持的格式及服务组合给出明确失败。
- 注册额外的测试策略后，工厂可以创建其客户端且无需新增工厂分支；重复格式注册与未知格式明确失败。
- 注册测试认证策略可用于支持的协议，无需修改工厂或消息适配；重复认证注册、未知认证、非法组合明确失败，同一协议更换认证保持请求内容一致。
- OpenAI 两种格式的实际路由各自固定；Azure 认证修改不影响 Anthropic、Gemini 或普通 OpenAI 的请求行为。
- 工厂不依赖具体 Provider 构造，公共 Provider 契约不包含测试、错误文案与缓存管理；用行为测试和对应结构检查共同验证职责边界。
- 系统为全新开发，不实现旧数据转换和回滚兼容；只重建迁移源码，不自动删除本机数据库或修改安全存储键。
- 复用现有 MSTest / Microsoft.Testing.Platform，执行命令前核对测试平台参数；不删除或降低有效断言。

```shell
dotnet build src/core/PeonyAI/PeonyAI.csproj
dotnet build PeonyAI.slnx
npm --prefix src/app/desktop run build
npm --prefix src/app/desktop run lint
```

- 模型、迁移及 Electron 测试采用仓库现有运行方式与最窄过滤；实际命令和结果写入实施记录。
- 真实云端调用需要 Owner 本机已有凭据与服务；不得向模型索取或回显密钥。环境缺失时明确列为未验证。
- 不提交、不推送、不创建 PR，不覆盖 Owner 正在进行的修改。

## 5. 风险与待确认项

- ApiFormat / EndpointType / AuthenticationMethod 维度、核心内部连接上下文和复用方案已获 Owner 确认。
- 本轮实现无认证、API Key、Azure CLI 与客户端密钥；其他云签名认证以测试策略证明扩展边界，真实厂商接入需明确规范与 SDK 证据。
- Owner 最新确认覆盖旧配置兼容要求；三个 Provider 仅保留当前模型的单个初始迁移，旧开发数据库不支持原地升级。
- 实体字段使用当前领域语义；模型配置的三个枚举均以字符串存储，不依赖旧枚举数值解释。
- 全量 lint 可能包含生成 SDK 文件，遵循既有自有源码验证边界并报告，不修改第三方产物。
