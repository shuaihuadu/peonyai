# 应用与开发编排

- `desktop/`：Electron 桌面客户端，发布时自行启动内嵌 `PeonyAI.Api`。
- `PeonyAI.AppHost/`：Aspire 17.0.1 开发入口，编排 API 与 Electron，不参与桌面打包或生产部署。

## 联合开发

需要 .NET 11 SDK、Node.js、npm 和 Aspire CLI 17.0.1；此编排不需要容器运行时。

首次准备，在仓库根目录执行：

```sh
dotnet tool install --global Aspire.Cli --version 17.0.1
npm ci --prefix src/app/desktop
```

启动：

```sh
aspire run --apphost src/app/PeonyAI.AppHost/PeonyAI.AppHost.csproj
```

CLI 输出 Dashboard 地址。开发时 Vite 监听 `localhost:19800`，API 默认绑定 `127.0.0.1:19900`。若 API 端口被占用，只覆盖 AppHost 的 `PeonyAI:ApiPort`：

```sh
PeonyAI__ApiPort=19901 aspire run --apphost src/app/PeonyAI.AppHost/PeonyAI.AppHost.csproj
```

AppHost 将同一个 API 地址和启动令牌传给 API 与 Electron；Electron 等 `/health` 就绪后启动。Vite 端口不随 API 变化。修改配置后须重启 AppHost；主进程或 preload 变更后也要重启 Electron，页面热更新不会更新已经运行的主进程。停止 AppHost 会回收所管理的子进程。

发布版不使用开发端口配置。API 由系统在实际绑定时分配回环端口；本地服务状态及诊断可在桌面设置中查看，不需要手工填写端口。

SQLite、检查点与 Electron 凭据存放在操作系统本地应用数据目录下的 `PeonyAI/aspire`，不复用正常桌面用户数据。开发数据持续保留，不随 AppHost 停止而删除。

API 仅在开发环境且配置了 OTLP 接收端时导出日志、HTTP 链路和指标；不注册模型内容采集，健康轮询与模型兼容入口不生成入站请求链路。非 Aspire 启动方式和桌面发布流程保持不变。

## 工作区数据库

API 默认使用数据目录下的 `peonyai.db`，应用服务直接注入所需的领域仓储接口。CRUD 实现在公共 `PeonyAI.Persistence.EntityFrameworkCore` 项目；SQLite、SQL Server、PostgreSQL 项目只负责连接、类型与表映射，以及各自的迁移。各仓储由 DI 独立注册，不再通过聚合存储转发。

通过宿主配置选择 Provider，变更后重启 API：

| 环境变量                             | 配置键                              | 用途                                                         |
| ------------------------------------ | ----------------------------------- | ------------------------------------------------------------ |
| `PEONYAI_DATABASE_PROVIDER`          | `PeonyAI:Database:Provider`         | `Sqlite`（默认）、`SqlServer` 或 `PostgreSql`，不区分大小写  |
| `PEONYAI_DATABASE_CONNECTION_STRING` | `PeonyAI:Database:ConnectionString` | SQL Server/PostgreSQL 连接字符串，必须显式指定服务器与数据库 |

上述环境变量键优先于对应的分层配置键。SQLite 使用 `PEONYAI_DATA_DIR` 下的文件，不读取远程连接字符串。SQL Server 要求支持原生 `json` 类型的 SQL Server 2025 或对应 Azure SQL 服务；PostgreSQL 使用 `jsonb`。连接凭据由宿主配置提供，不写入工作区应用设置，不提交到仓库。

切换 Provider 是选择另一数据库，不会自动复制原数据库的数据；检查点和 Electron 凭据仍保存在本地。SQL Server 的应用设置值以包含原始 JSON 文本的单元素字符串数组写入原生 `json` 列，以支持字符串、数字、布尔值和 `null`，读取后保持原有设置接口与文本内容。

### 迁移与初始化

独立的 `PeonyAI.Migrator` 先执行 EF 结构迁移，再初始化默认资料、内置技能目录和默认 Peony Agent。重复运行不会覆盖已有设置。`dotnet ef database update` 只更新数据库结构，不写入这些默认数据。

Aspire 和打包后的 Electron 会用相同的数据目录与数据库配置先运行 Migrator，成功后再启动 API。单独启动 API 前，也须用相同配置运行 Migrator；API 本身不执行迁移或写入默认数据。流程与边界见[持久化迁移实施范围](../../docs/04-implementation/persistence-migrator/scope.md)。

已有业务表但没有 EF 迁移历史的数据库会被拒绝，不自动生成基线、删除表或覆盖数据。旧 `PeonySqliteStore` 数据库不能直接交由新 Provider 接管；需要保留数据时，应先备份并明确制定数据迁移方案。

修改模型后，在仓库根目录使用 EF CLI 为三个 Provider 分别生成迁移，避免手写迁移结构。以下命令以 SQLite 为例；SQL Server/PostgreSQL 同步替换项目名与上下文名：

```sh
dotnet ef migrations add NextWorkspaceChange --project src/providers/persistence/PeonyAI.Persistence.EntityFrameworkCore.Sqlite --startup-project src/providers/persistence/PeonyAI.Persistence.EntityFrameworkCore.Sqlite --context SqliteWorkspaceContext --output-dir Migrations
dotnet ef migrations has-pending-model-changes --project src/providers/persistence/PeonyAI.Persistence.EntityFrameworkCore.Sqlite --startup-project src/providers/persistence/PeonyAI.Persistence.EntityFrameworkCore.Sqlite --context SqliteWorkspaceContext
```

设计时工厂只构造上下文，不连接数据库或执行初始化。迁移生成后需检查版权头、UTF-8 无 BOM 和 LF 行尾，并运行对应 Provider 验证。
