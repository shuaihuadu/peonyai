// Copyright (c) ShuaiHua Du. All rights reserved.

using System.ComponentModel.DataAnnotations;

namespace PeonyAI.ContentDecoder.AzureDocumentIntelligence;

/// <summary>
/// 配置 Azure AI Document Intelligence 内容解码器。
/// </summary>
public sealed class AzureDocumentIntelligenceContentDecoderOptions
{
    /// <summary>
    /// 获取或设置 Azure AI Document Intelligence 服务终结点。
    /// </summary>
    [Required]
    public required Uri Endpoint { get; set; }

    /// <summary>
    /// 获取或设置 Azure AI Document Intelligence API Key。
    /// </summary>
    [Required]
    [MinLength(1)]
    public required string ApiKey { get; set; }

    /// <summary>
    /// 获取或设置用于文档解析的模型标识。
    /// </summary>
    [Required]
    [MinLength(1)]
    public string ModelId { get; set; } = "prebuilt-layout";
}