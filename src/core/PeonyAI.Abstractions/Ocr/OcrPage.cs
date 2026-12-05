// Copyright (c) ShuaiHua Du. All rights reserved.

namespace PeonyAI;

/// <summary>
/// 表示 OCR 识别结果中的一页文本。
/// </summary>
public sealed record class OcrPage
{
    /// <summary>
    /// 获取页面在原始内容中的一基页码。
    /// </summary>
    public required int PageNumber { get; init; }

    /// <summary>
    /// 获取页面中识别出的文本。
    /// </summary>
    public required string Content { get; init; }
}
