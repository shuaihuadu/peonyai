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

CLI 输出 Dashboard 地址。API 绑定 `127.0.0.1` 随机端口，健康检查使用 `/health`；Electron 等 API 就绪后启动，并通过环境变量接收地址和随机访问令牌。停止 AppHost 会回收所管理的子进程。

SQLite、检查点与 Electron 凭据存放在操作系统本地应用数据目录下的 `PeonyAI/aspire`，不复用正常桌面用户数据。开发数据持续保留，不随 AppHost 停止而删除。

API 仅在开发环境且配置了 OTLP 接收端时导出日志、HTTP 链路和指标；不注册模型内容采集，健康轮询与模型兼容入口不生成入站请求链路。非 Aspire 启动方式和桌面发布流程保持不变。
