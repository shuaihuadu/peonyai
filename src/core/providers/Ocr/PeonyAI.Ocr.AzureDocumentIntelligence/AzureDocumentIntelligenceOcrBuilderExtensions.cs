// Copyright (c) ShuaiHua Du. All rights reserved.

using Azure;
using Azure.AI.DocumentIntelligence;
using Azure.Core;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Options;

namespace PeonyAI.Ocr.AzureDocumentIntelligence;

/// <summary>
/// 提供 Azure AI Document Intelligence OCR Provider 的 Builder DSL 注册入口。
/// </summary>
public static class AzureDocumentIntelligenceOcrBuilderExtensions
{
    /// <summary>
    /// 从 <c>PeonyAI:Ocr</c> 配置节注册 Azure AI Document Intelligence OCR Provider。
    /// </summary>
    /// <param name="builder">PeonyAI Builder DSL 入口。</param>
    /// <returns>供链式调用的 <paramref name="builder"/>。</returns>
    public static IPeonyAIBuilder UseAzureDocumentIntelligenceOcr(this IPeonyAIBuilder builder)
    {
        ArgumentNullException.ThrowIfNull(builder);

        builder.Services
            .AddOptions<AzureDocumentIntelligenceOcrOptions>()
            .Bind(builder.Configuration.GetSection("PeonyAI:Ocr"))
            .ValidateDataAnnotations()
            .ValidateOnStart();
        builder.Services.AddSingleton<IOcrProvider>(serviceProvider =>
        {
            AzureDocumentIntelligenceOcrOptions options = serviceProvider
                .GetRequiredService<IOptions<AzureDocumentIntelligenceOcrOptions>>()
                .Value;
            DocumentIntelligenceClient client = new(options.Endpoint, new AzureKeyCredential(options.ApiKey));
            return new AzureDocumentIntelligenceOcrProvider(client);
        });
        return builder;
    }

    /// <summary>
    /// 使用 Microsoft Entra 凭据注册 Azure AI Document Intelligence OCR Provider。
    /// </summary>
    /// <param name="builder">PeonyAI Builder DSL 入口。</param>
    /// <param name="endpoint">Azure AI Document Intelligence 服务终结点。</param>
    /// <param name="credential">用于访问服务的令牌凭据。</param>
    /// <returns>供链式调用的 <paramref name="builder"/>。</returns>
    public static IPeonyAIBuilder UseAzureDocumentIntelligenceOcr(
        this IPeonyAIBuilder builder,
        Uri endpoint,
        TokenCredential credential)
    {
        ArgumentNullException.ThrowIfNull(credential);
        return Register(builder, endpoint, new DocumentIntelligenceClient(endpoint, credential));
    }

    /// <summary>
    /// 使用 API Key 注册 Azure AI Document Intelligence OCR Provider。
    /// </summary>
    /// <param name="builder">PeonyAI Builder DSL 入口。</param>
    /// <param name="endpoint">Azure AI Document Intelligence 服务终结点。</param>
    /// <param name="apiKey">用于访问服务的 API Key。</param>
    /// <returns>供链式调用的 <paramref name="builder"/>。</returns>
    public static IPeonyAIBuilder UseAzureDocumentIntelligenceOcr(
        this IPeonyAIBuilder builder,
        Uri endpoint,
        string apiKey)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(apiKey);
        return Register(builder, endpoint, new DocumentIntelligenceClient(endpoint, new AzureKeyCredential(apiKey)));
    }

    private static IPeonyAIBuilder Register(
        IPeonyAIBuilder builder,
        Uri endpoint,
        DocumentIntelligenceClient client)
    {
        ArgumentNullException.ThrowIfNull(builder);
        ArgumentNullException.ThrowIfNull(endpoint);

        builder.Services.AddSingleton<IOcrProvider>(new AzureDocumentIntelligenceOcrProvider(client));
        return builder;
    }
}
