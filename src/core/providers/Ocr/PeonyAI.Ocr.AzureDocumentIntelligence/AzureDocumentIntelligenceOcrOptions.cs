// Copyright (c) ShuaiHua Du. All rights reserved.

using System.ComponentModel.DataAnnotations;

namespace PeonyAI.Ocr.AzureDocumentIntelligence;

/// <summary>
/// 配置 Azure AI Document Intelligence OCR Provider 连接。
/// </summary>
public sealed class AzureDocumentIntelligenceOcrOptions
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
}