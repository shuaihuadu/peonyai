// Copyright (c) ShuaiHua Du. All rights reserved.

using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.DependencyInjection.Extensions;

namespace PeonyAI.ContentDecoder;

/// <summary>
/// 提供内置知识库内容解码器的 Builder DSL 注册入口。
/// </summary>
public static class KnowledgeBaseContentDecoderBuilderExtensions
{
    /// <summary>
    /// 注册纯文本、Markdown、PDF 和 Word Open XML 知识库内容解码器。
    /// </summary>
    /// <param name="builder">PeonyAI Builder DSL 入口。</param>
    /// <returns>供链式调用的 <paramref name="builder"/>。</returns>
    public static IPeonyAIBuilder UseKnowledgeBaseContentDecoders(this IPeonyAIBuilder builder)
    {
        ArgumentNullException.ThrowIfNull(builder);

        builder.Services.TryAddEnumerable(
            ServiceDescriptor.Singleton<IKnowledgeBaseContentDecoder, TextKnowledgeBaseContentDecoder>());
        builder.Services.TryAddEnumerable(
            ServiceDescriptor.Singleton<IKnowledgeBaseContentDecoder, PdfKnowledgeBaseContentDecoder>());
        builder.Services.TryAddEnumerable(
            ServiceDescriptor.Singleton<IKnowledgeBaseContentDecoder, WordKnowledgeBaseContentDecoder>());
        builder.Services.TryAddEnumerable(
            ServiceDescriptor.Singleton<IKnowledgeBaseContentDecoder, ExcelKnowledgeBaseContentDecoder>());
        builder.Services.TryAddEnumerable(
            ServiceDescriptor.Singleton<IKnowledgeBaseContentDecoder, PowerPointKnowledgeBaseContentDecoder>());

        return builder;
    }
}
