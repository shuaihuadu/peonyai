// Copyright (c) ShuaiHua Du. All rights reserved.

namespace PeonyAI;

/// <summary>
/// 定义知识库内容解码器 Provider 的稳定名称。
/// </summary>
public static class KnowledgeBaseContentDecoderProviderNames
{
    /// <summary>
    /// 内置本地内容解码器 Provider。
    /// </summary>
    public const string BuiltIn = "BuiltIn";

    /// <summary>
    /// Azure AI Document Intelligence 内容解码器 Provider。
    /// </summary>
    public const string AzureDocumentIntelligence = "AzureDocumentIntelligence";
}