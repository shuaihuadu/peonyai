// Copyright (c) ShuaiHua Du. All rights reserved.

namespace PeonyAI.Migrator;

internal sealed class MigratorWorker(
    IServiceScopeFactory scopeFactory,
    IHostApplicationLifetime applicationLifetime,
    ILogger<MigratorWorker> logger) : BackgroundService
{
    public int ExitCode { get; private set; } = 1;

    protected override async Task ExecuteAsync(CancellationToken stoppingToken)
    {
        try
        {
            await using (AsyncServiceScope scope = scopeFactory.CreateAsyncScope())
            {
                DatabaseMigrationExecutor migrator = scope.ServiceProvider.GetRequiredService<DatabaseMigrationExecutor>();
                DatabaseMigrationResult result = await migrator.MigrateAsync(stoppingToken).ConfigureAwait(false);
                logger.LogInformation(
                    "数据库迁移及种子初始化完成：新建数据库 {DatabaseCreated}，本次应用 {AppliedCount} 项，累计 {TotalApplied} 项。",
                    result.DatabaseCreated,
                    result.AppliedMigrations.Count,
                    result.TotalAppliedInDatabase);
            }

            stoppingToken.ThrowIfCancellationRequested();
            this.ExitCode = 0;
        }
        catch (OperationCanceledException) when (stoppingToken.IsCancellationRequested)
        {
            logger.LogInformation("数据库初始化已取消。");
        }
        catch (Exception exception)
        {
            logger.LogCritical("数据库初始化失败：异常类型 {ErrorType}。", exception.GetType().Name);
        }
        finally
        {
            applicationLifetime.StopApplication();
        }
    }
}
