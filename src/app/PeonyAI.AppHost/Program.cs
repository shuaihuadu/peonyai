// Copyright (c) ShuaiHua Du. All rights reserved.

IDistributedApplicationBuilder builder = DistributedApplication.CreateBuilder(args);
const int DefaultApiPort = 19900;
string? configuredApiPort = builder.Configuration["PeonyAI:ApiPort"];
int apiPort = DefaultApiPort;
if (configuredApiPort is not null && (!int.TryParse(configuredApiPort, out apiPort) || apiPort is < 1 or > 65535))
{
    throw new InvalidOperationException("PeonyAI:ApiPort must be an integer between 1 and 65535.");
}

string dataDirectory = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), "PeonyAI", "aspire");
string token = Guid.NewGuid().ToString("N");
IResourceBuilder<ParameterResource> hostToken = builder.AddParameter("host-token", () => token, secret: true);

IResourceBuilder<DotnetProjectResource> migrator = builder
    .AddDotnetProject("migrator", Path.Combine("..", "..", "providers", "persistence", "PeonyAI.Migrator", "PeonyAI.Migrator.csproj"), options => options.ExcludeLaunchProfile = true)
    .WithEnvironment("PEONYAI_DATA_DIR", dataDirectory)
    .WithEnvironment("PEONYAI_DATABASE_PROVIDER", "Sqlite");

IResourceBuilder<DotnetProjectResource> api = builder
    .AddDotnetProject("api", Path.Combine("..", "..", "webapi", "PeonyAI.Api", "PeonyAI.Api.csproj"), options => options.ExcludeLaunchProfile = true)
    .WithHttpEndpoint(port: apiPort, targetPort: apiPort, name: "http", isProxied: false)
    .WithEnvironment("PEONYAI_DATA_DIR", dataDirectory)
    .WithEnvironment("PEONYAI_DATABASE_PROVIDER", "Sqlite")
    .WithEnvironment("ASPNETCORE_ENVIRONMENT", "Development")
    .WithEnvironment("PEONYAI_HOST_TOKEN", hostToken)
    .WithHttpHealthCheck("/health")
    .WaitForCompletion(migrator);

ReferenceExpression hostUrl = ReferenceExpression.Create($"http://127.0.0.1:{api.GetEndpoint("http").Property(EndpointProperty.Port)}");
api.WithEnvironment("PEONYAI_HOST_URL", hostUrl);

builder.AddJavaScriptApp("desktop", Path.Combine("..", "desktop"), "dev")
    .WithEnvironment("PEONYAI_HOST_URL", hostUrl)
    .WithEnvironment("PEONYAI_HOST_TOKEN", hostToken)
    .WithEnvironment("PEONYAI_DESKTOP_DATA_DIR", Path.Combine(dataDirectory, "desktop"))
    .WaitFor(api);

await builder.Build().RunAsync().ConfigureAwait(false);
