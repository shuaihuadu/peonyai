// Copyright (c) ShuaiHua Du. All rights reserved.

using OpenTelemetry;
using OpenTelemetry.Metrics;
using OpenTelemetry.Trace;

namespace PeonyAI.Api.Extensions;

internal static class TelemetryExtensions
{
    internal static void AddDevelopmentTelemetry(WebApplicationBuilder builder)
    {
        if (!builder.Environment.IsDevelopment() || string.IsNullOrWhiteSpace(builder.Configuration["OTEL_EXPORTER_OTLP_ENDPOINT"]))
        {
            return;
        }

        builder.Logging.AddOpenTelemetry(options => options.IncludeScopes = false);
        builder.Services.AddOpenTelemetry()
            .WithMetrics(metrics => metrics.AddAspNetCoreInstrumentation().AddHttpClientInstrumentation())
            .WithTracing(tracing => tracing
                .AddAspNetCoreInstrumentation(options => options.Filter = context =>
                    !context.Request.Path.StartsWithSegments("/health")
                    && !context.Request.Path.StartsWithSegments("/compat"))
                .AddHttpClientInstrumentation())
            .UseOtlpExporter();
    }
}
