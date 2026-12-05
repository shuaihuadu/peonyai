// Copyright (c) ShuaiHua Du. All rights reserved.

using UglyToad.PdfPig;
using UglyToad.PdfPig.Content;
using UglyToad.PdfPig.DocumentLayoutAnalysis.TextExtractor;

namespace PeonyAI.ContentDecoder;

/// <summary>
/// 将 PDF 内容按页面解码为文本分区。
/// </summary>
internal sealed class PdfKnowledgeBaseContentDecoder : IKnowledgeBaseContentDecoder
{
    /// <inheritdoc />
    public string ProviderName => KnowledgeBaseContentDecoderProviderNames.BuiltIn;

    /// <inheritdoc />
    public bool SupportsContentType(string contentType)
    {
        return contentType.StartsWith("application/pdf", StringComparison.OrdinalIgnoreCase);
    }

    /// <inheritdoc />
    public Task<KnowledgeBaseDecodedContent> DecodeAsync(
        Stream content,
        string contentType,
        CancellationToken ct = default)
    {
        ArgumentNullException.ThrowIfNull(content);
        ArgumentException.ThrowIfNullOrWhiteSpace(contentType);

        List<KnowledgeBaseContentSection> sections = [];
        using PdfDocument document = PdfDocument.Open(content);
        foreach (Page page in document.GetPages())
        {
            ct.ThrowIfCancellationRequested();
            string pageContent = NormalizeNewlines(ContentOrderTextExtractor.GetText(page) ?? string.Empty);
            sections.Add(new KnowledgeBaseContentSection
            {
                Number = page.Number,
                Content = pageContent,
                SentencesAreComplete = false,
            });
        }

        return Task.FromResult(new KnowledgeBaseDecodedContent
        {
            Sections = sections,
        });
    }

    private static string NormalizeNewlines(string content)
    {
        return content.Replace("\r\n", "\n", StringComparison.Ordinal)
            .Replace('\r', '\n');
    }
}
