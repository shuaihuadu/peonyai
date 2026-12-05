// Copyright (c) ShuaiHua Du. All rights reserved.

namespace PeonyAI;

/// <summary>
/// 提供知识库业务服务的 Builder DSL 注册入口。
/// </summary>
public static class KnowledgeBaseBuilderExtensions
{
    /// <summary>
    /// 注册默认知识库文档服务。
    /// </summary>
    /// <param name="builder">PeonyAI 构建器。</param>
    /// <returns>当前 PeonyAI 构建器。</returns>
    public static IPeonyAIBuilder UseDefaultKnowledgeBaseService(this IPeonyAIBuilder builder)
    {
        ArgumentNullException.ThrowIfNull(builder);

        builder.Services.AddScoped<IKnowledgeBaseService, KnowledgeBaseService>();
        builder.Services.AddScoped<IKnowledgeBaseDocumentService, KnowledgeBaseDocumentService>();

        return builder;
    }
}
