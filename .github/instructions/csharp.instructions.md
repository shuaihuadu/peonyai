---
description: "编写、修改或评审 PeonyAI C# 代码时使用：覆盖后端分层、编码风格、EF Core 和构建验证。"
applyTo: "**/*.cs"
---

# C# 规范

## 后端职责

先按 [AGENTS.md](../../AGENTS.md) 确定职责和依赖方向。不要延续已有的越层实现；需要改变分层边界时，先说明原因、影响与替代方案并得到 Owner 确认。

| 层 | 职责与边界 |
| --- | --- |
| WebApi | 负责路由、绑定与请求格式校验、认证授权、限流、上传、流式响应和取消传播。将从 `HttpContext`、Claims 等取到的调用者信息作为明确参数传入 Service，将返回值或异常映射为 HTTP 状态码、响应 DTO 或 Problem Details；重复映射放在全局异常处理或统一组件。不直接调用 Repository，不做业务授权、状态流转、跨资源编排或事务控制。 |
| Service | 负责业务授权、状态转换、跨资源操作顺序、事务边界与失败语义，使用业务 DTO、值对象及调用者标识。通过 `IPersistenceProvider` 等抽象端口访问能力；不依赖 HTTP 概念或 EF Core、Redis 等具体 Provider SDK。 |
| Repository | 负责读取与保存，包括查询、分页、映射、并发与数据库约束。返回 Model、查询结果或数据访问异常，不泄漏 Entity、`DbContext` 或 Provider 私有类型。不读取请求上下文，不做业务授权、不决定业务状态、不编排跨仓储事务，不调用外部模型或业务 Service。 |

Controller 或 Endpoint 只做「绑定请求、调用 Service、映射响应」。出现跨实体校验、聚合、状态判断时，先确认是否应下沉到 Service。

- 流式响应一旦开始，不在服务端静默重试同一次调用或切换上游。失败时按当前协议报告错误或结束流，并释放本次调用占用的资源。

## 代码与命名

- 使用文件作用域命名空间、显式类型（不用 `var`）、实例成员 `this.`（主构造函数参数除外）。有构造参数时使用主构造函数，无参类不写空 `()`。
- 新增或修改代码时，优先使用当前 SDK 与 `LangVersion` 支持、表达更清楚且行为等价的写法。不为采用新语法调整语言版本、升级依赖或重写无关代码。
- 每个新类或接口独立成文件；无派生类型的私有或内部类使用 `sealed`；不依赖实例的成员使用 `static`。
- 异步方法以 `Async` 结尾，按调用场景使用 `ConfigureAwait(false)`。正确处理可空类型和 `IDisposable`，将警告视为错误。
- `CancellationToken cancellationToken` 放在参数末尾。公开接口沿用相邻契约的 `= default` 惯例，内部方法不强制设默认值。默认向可取消的下游操作传递当前令牌；取消后仍需完成的清理（如读完子进程输出）可例外。
- 领域模型用 `{Concept}`，持久化用 `{Concept}Entity`，应用结果用 `{Concept}{Action}Result`。仅 API 边界使用 `{Concept}{Action}Request`、`{Concept}Response`、`{Concept}ListItemResponse`、`{Concept}DetailResponse` 和 `PagedResponse<{ItemResponse}>`。
- 错误和异常消息用英文，日志和注释不使用 emoji。

## 注释与日志

- 公共类、接口和成员用中文 XML 文档。`<summary>` 简述用途，参数和返回值分别写在对应标签；属性写明「获取」「设置」或「获取或设置」。容易误解的默认行为、允许或拒绝条件、空结果含义和副作用，按需在 `<remarks>` 说明。已有接口文档通过 `<inheritdoc />` 复用。
- `<see cref="..." />` 只引用编译器能解析的符号；命名空间、尚未实现或不在当前依赖中的名称用 `<c>`，不为文档引用新增依赖。
- 代码注释用简明中文解释不明显的业务规则，例如单位、边界是否包含、为什么依赖操作顺序，以及失败后哪些步骤不会执行。只写当前行为，随代码一起更新；不逐行复述、不写修改历史、不把计划当成实现。可保留 ADR、HD 追溯引用。
- 关键操作复用现有 `ILogger` 或日志封装，结构化记录操作、结果和安全的定位信息。不记录密钥、令牌或连接凭据，默认不记录请求或响应正文，不直接序列化完整请求或配置。事务提交后才记录成功，正常取消不记为系统故障，避免同一异常在多层重复记录。

## 引用与持久化

- 通过项目的 `GlobalUsings.cs` 管理全局引用，不在 `.csproj` 中散加 `<Using>`。只全局引用多数源码使用的基础命名空间，或构成项目编程模型且不模糊边界的框架命名空间。
- 少量文件使用的专用 API 和业务或适配器扩展方法保留文件级 `using`（例如 `PeonyAI.Persistence.EFCore.Mapping`）。删除文件级引用前确认已被全局引用覆盖；调整后构建对应项目并确认没有 `IDE0005`。
- JSON 只使用 `System.Text.Json`。EF Core 映射显式指定 Provider 原生 JSON 类型，如 PostgreSQL `jsonb`、SQL Server `json`；属性和列名按业务语义命名，不加 `Json` 后缀。
- EF Core 关联查询优先使用可由数据库翻译的投影，避免逐项查库。父子列表先稳定排序并分页父项，再加载所需子项；需要分批或拆分查询时，验证查询次数有界且关联结果完整。
- 使用 `dotnet ef migrations add` 生成 Migration、Designer 和 ModelSnapshot，禁止手写或复制。仅在 CLI 无法生成必要的数据转换时，才可最小修改生成结果并说明原因和验证方式。
- C# 改动后必须运行相关项目的 `dotnet build`。
