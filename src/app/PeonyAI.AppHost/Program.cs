// Copyright (c) ShuaiHua Du. All rights reserved.

using Aspire.Hosting.Dotnet;

IDistributedApplicationBuilder builder = DistributedApplication.CreateBuilder(args);
string dataDirectory = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), "PeonyAI", "aspire");
string token = Guid.NewGuid().ToString("N");
IResourceBuilder<ParameterResource> hostToken = builder.AddParameter("host-token", () => token, secret: true);

IResourceBuilder<DotnetProjectResource> api = builder
    .AddDotnetProject("api", Path.Combine("..", "..", "webapi", "PeonyAI.Api", "PeonyAI.Api.csproj"), options => options.ExcludeLaunchProfile = true)
    .WithHttpEndpoint(name: "http", isProxied: false)
    .WithEnvironment("PEONYAI_DATA_DIR", dataDirectory)
    .WithEnvironment("ASPNETCORE_ENVIRONMENT", "Development")
    .WithEnvironment("PEONYAI_HOST_TOKEN", hostToken)
    .WithHttpHealthCheck("/health");

ReferenceExpression hostUrl = ReferenceExpression.Create($"http://127.0.0.1:{api.GetEndpoint("http").Property(EndpointProperty.Port)}");
api.WithEnvironment("PEONYAI_HOST_URL", hostUrl);

builder.AddJavaScriptApp("desktop", Path.Combine("..", "desktop"), "dev")
    .WithEnvironment("PEONYAI_HOST_URL", hostUrl)
    .WithEnvironment("PEONYAI_HOST_TOKEN", hostToken)
    .WithEnvironment("PEONYAI_DESKTOP_DATA_DIR", Path.Combine(dataDirectory, "desktop"))
    .WaitFor(api);

await builder.Build().RunAsync().ConfigureAwait(false);
