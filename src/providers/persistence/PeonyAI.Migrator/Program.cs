// Copyright (c) ShuaiHua Du. All rights reserved.

try
{
    HostApplicationBuilder builder = Host.CreateApplicationBuilder(args);
    string dataDirectory = builder.Configuration["PEONYAI_DATA_DIR"]
        ?? builder.Configuration["PeonyAI:DataDirectory"]
        ?? Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.ApplicationData), "PeonyAI");
    builder.Services.AddPeonyAI(builder.Configuration).UsePersistence(Path.Combine(dataDirectory, "peonyai.db"));
    builder.Services.AddScoped<DatabaseMigrationExecutor>();
    builder.Services.AddScoped<IDatabaseSeedDataContributor, WorkspaceSeedDataContributor>();
    builder.Services.AddScoped<IDatabaseSeedDataContributor, PeonyAgentSeedDataContributor>();
    builder.Services.AddSingleton<MigratorWorker>();
    builder.Services.AddHostedService(serviceProvider => serviceProvider.GetRequiredService<MigratorWorker>());

    using IHost host = builder.Build();
    MigratorWorker worker = host.Services.GetRequiredService<MigratorWorker>();
    await host.RunAsync().ConfigureAwait(false);
    return worker.ExitCode;
}
catch (Exception exception)
{
    Console.Error.WriteLine($"Database initialization failed: {exception.GetType().Name}.");
    return 1;
}
