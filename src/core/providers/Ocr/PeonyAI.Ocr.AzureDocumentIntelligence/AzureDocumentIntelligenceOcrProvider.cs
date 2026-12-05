// Copyright (c) ShuaiHua Du. All rights reserved.

using Azure;
using Azure.AI.DocumentIntelligence;

namespace PeonyAI.Ocr.AzureDocumentIntelligence;

/// <summary>
/// 使用 Azure AI Document Intelligence 预生成读取模型识别图像和 PDF 文本。
/// </summary>
public sealed class AzureDocumentIntelligenceOcrProvider(DocumentIntelligenceClient client) : IOcrProvider
{
    private const string ModelId = "prebuilt-read";

    /// <inheritdoc />
    public async Task<OcrResult> RecognizeTextAsync(
        Stream content,
        string contentType,
        CancellationToken ct = default)
    {
        ArgumentNullException.ThrowIfNull(content);
        ArgumentException.ThrowIfNullOrWhiteSpace(contentType);

        if (!AzureDocumentIntelligenceContentTypes.IsSupported(contentType))
        {
            throw new NotSupportedException($"Content type '{contentType}' is not supported by Azure Document Intelligence OCR.");
        }

        BinaryData document = await BinaryData.FromStreamAsync(content, ct).ConfigureAwait(false);

        try
        {
            Operation<AnalyzeResult> operation = await client.AnalyzeDocumentAsync(
                WaitUntil.Completed,
                ModelId,
                document,
                ct).ConfigureAwait(false);

            return CreateResult(operation.Value.Pages);
        }
        catch (RequestFailedException exception) when (exception.Status == 400)
        {
            throw new InvalidDataException("The content is invalid or could not be recognized.", exception);
        }
    }

    internal static OcrResult CreateResult(IReadOnlyList<DocumentPage> documentPages)
    {
        List<OcrPage> pages = new(documentPages.Count);
        foreach (DocumentPage page in documentPages)
        {
            pages.Add(new OcrPage
            {
                PageNumber = page.PageNumber,
                Content = string.Join(Environment.NewLine, page.Lines.Select(line => line.Content)),
            });
        }

        return new OcrResult { Pages = pages };
    }
}
