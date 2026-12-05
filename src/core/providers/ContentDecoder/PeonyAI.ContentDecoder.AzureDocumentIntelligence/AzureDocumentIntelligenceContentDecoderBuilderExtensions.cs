// Copyright (c) ShuaiHua Du. All rights reserved.

using Azure;
using Azure.AI.DocumentIntelligence;
using Azure.Core;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Options;

namespace PeonyAI.ContentDecoder.AzureDocumentIntelligence;

/// <summary>
/// 提供 Azure AI Document Intelligence 内容解码器的 Builder DSL 注册入口。
/// </summary>
public static class AzureDocumentIntelligenceContentDecoderBuilderExtensions
{
    /// <summary>
    /// 从 <c>PeonyAI:ContentDecoder:AzureDocumentIntelligence</c> 配置节注册内容解码器。
    /// </summary>
    /// <param name="builder">PeonyAI Builder DSL 入口。</param>
    /// <returns>供链式调用的 <paramref name="builder"/>。</returns>
    public static IPeonyAIBuilder UseAzureDocumentIntelligenceContentDecoder(this IPeonyAIBuilder builder)
    {
        ArgumentNullException.ThrowIfNull(builder);

        builder.Services
            .AddOptions<AzureDocumentIntelligenceContentDecoderOptions>()
            .Bind(builder.Configuration.GetSection("PeonyAI:ContentDecoder:AzureDocumentIntelligence"))
            .ValidateDataAnnotations()
            .ValidateOnStart();
        builder.Services.AddSingleton<IKnowledgeBaseContentDecoder>(serviceProvider =>
        {
            AzureDocumentIntelligenceContentDecoderOptions options = serviceProvider
                .GetRequiredService<IOptions<AzureDocumentIntelligenceContentDecoderOptions>>()
                .Value;
            DocumentIntelligenceClient client = new(options.Endpoint, new AzureKeyCredential(options.ApiKey));
            return new AzureDocumentIntelligenceContentDecoder(client, options.ModelId);
        });
        return builder;
    }

    /// <summary>
    /// 使用 Microsoft Entra 凭据注册 Azure AI Document Intelligence 内容解码器。
    /// </summary>
    /// <param name="builder">PeonyAI Builder DSL 入口。</param>
    /// <param name="endpoint">Azure AI Document Intelligence 服务终结点。</param>
    /// <param name="credential">用于访问服务的令牌凭据。</param>
    /// <param name="modelId">用于文档解析的模型标识。</param>
    /// <returns>供链式调用的 <paramref name="builder"/>。</returns>
    public static IPeonyAIBuilder UseAzureDocumentIntelligenceContentDecoder(
        this IPeonyAIBuilder builder,
        Uri endpoint,
        TokenCredential credential,
        string modelId = "prebuilt-layout")
    {
        ArgumentNullException.ThrowIfNull(credential);
        return Register(builder, endpoint, new DocumentIntelligenceClient(endpoint, credential), modelId);
    }

    private static IPeonyAIBuilder Register(
        IPeonyAIBuilder builder,
        Uri endpoint,
        DocumentIntelligenceClient client,
        string modelId)
    {
        ArgumentNullException.ThrowIfNull(builder);
        ArgumentNullException.ThrowIfNull(endpoint);
        ArgumentException.ThrowIfNullOrWhiteSpace(modelId);

        builder.Services.AddSingleton<IKnowledgeBaseContentDecoder>(
            new AzureDocumentIntelligenceContentDecoder(client, modelId));
        return builder;
    }
}
