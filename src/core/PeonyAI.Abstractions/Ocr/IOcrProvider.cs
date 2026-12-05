// Copyright (c) ShuaiHua Du. All rights reserved.

namespace PeonyAI;

/// <summary>
/// 定义从图像或文档内容中识别结构化文本的 OCR Provider 端口。
/// </summary>
public interface IOcrProvider
{
    /// <summary>
    /// 从内容流中识别按页排列的文本。
    /// </summary>
    /// <param name="content">待识别的图像或文档内容流。</param>
    /// <param name="contentType">内容的 MIME 类型。</param>
    /// <param name="ct">取消令牌。</param>
    /// <returns>按原文顺序排列的 OCR 识别结果。</returns>
    /// <remarks>Provider 不拥有 <paramref name="content"/>，不得释放调用方传入的流。</remarks>
    /// <exception cref="NotSupportedException">当前 Provider 不支持指定内容类型。</exception>
    /// <exception cref="InvalidDataException">内容损坏或无法识别。</exception>
    Task<OcrResult> RecognizeTextAsync(
        Stream content,
        string contentType,
        CancellationToken ct = default);
}
