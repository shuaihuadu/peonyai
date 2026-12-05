// Copyright (c) ShuaiHua Du. All rights reserved.

using PeonyAI;
using PeonyAI.Persistence.EFCore;
using PeonyAI.Persistence.EFCore.Postgres.DependencyInjection;
using PeonyAI.Persistence.EFCore.SqlServer.DependencyInjection;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Logging;

HostApplicationBuilder hostBuilder = Host.CreateApplicationBuilder(args);

string providerName = hostBuilder.Configuration["PeonyAI:Persistence:Provider"]
    ?? throw new InvalidOperationException("Missing configuration 'PeonyAI:Persistence:Provider'. Expected 'SqlServer' or 'Postgres'.");
string connectionString = hostBuilder.Configuration.GetConnectionString("PeonyAI")
    ?? throw new InvalidOperationException("Missing configuration 'ConnectionStrings:PeonyAI'.");

IPeonyAIBuilder peonyaiBuilder = hostBuilder.Services.AddPeonyAI(hostBuilder.Configuration);

_ = providerName switch
{
    "SqlServer" => peonyaiBuilder.UseSqlServer(connectionString),
    "Postgres" => peonyaiBuilder.UsePostgres(connectionString),
    _ => throw new InvalidOperationException($"Unknown PeonyAI:Persistence:Provider '{providerName}'. Expected 'SqlServer' or 'Postgres'."),
};

// PeonyAI.Migrator 只装配 IPersistenceProvider 这一个端口，不调用 IPeonyAIBuilder.Build()——
// Build() 会强制校验 FileStorage/Cache/Queue/LLM 全部端口均已注册（IPeonyAIBuilder.Build()
// 的 EnsureRequiredPortRegistered 系列检查），Migrator 不需要也不装配这四个端口。
using IHost host = hostBuilder.Build();
using IServiceScope scope = host.Services.CreateScope();

ILogger<Program> logger = scope.ServiceProvider.GetRequiredService<ILogger<Program>>();

try
{
    MigrationRunner runner = scope.ServiceProvider.GetRequiredService<MigrationRunner>();

    await runner.MigrateAsync().ConfigureAwait(false);
    await runner.SeedAsync().ConfigureAwait(false);

    logger.LogInformation("PeonyAI.Migrator completed successfully provider={ProviderName}", providerName);

    return 0;
}
catch (Exception ex)
{
    logger.LogCritical(ex, "PeonyAI.Migrator failed provider={ProviderName}", providerName);

    return 1;
}
