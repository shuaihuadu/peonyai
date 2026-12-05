// Copyright (c) ShuaiHua Du. All rights reserved.

namespace PeonyAI;

/// <summary>
/// 表示 OCR Provider 返回的结构化文本识别结果。
/// </summary>
public sealed record class OcrResult
{
    /// <summary>
    /// 获取按原文顺序排列的页面；未识别到文本时为空集合。
    /// </summary>
    public required IReadOnlyList<OcrPage> Pages { get; init; }
}
