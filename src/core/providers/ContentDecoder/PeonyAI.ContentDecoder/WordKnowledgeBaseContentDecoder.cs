// Copyright (c) ShuaiHua Du. All rights reserved.

using System.Text;
using DocumentFormat.OpenXml.Packaging;
using DocumentFormat.OpenXml.Wordprocessing;

namespace PeonyAI.ContentDecoder;

/// <summary>
/// 将 Word Open XML 内容按渲染分页符近似解码为文本分区。
/// </summary>
internal sealed class WordKnowledgeBaseContentDecoder : IKnowledgeBaseContentDecoder
{
    /// <inheritdoc />
    public string ProviderName => KnowledgeBaseContentDecoderProviderNames.BuiltIn;

    /// <inheritdoc />
    public bool SupportsContentType(string contentType)
    {
        return contentType.StartsWith(
            "application/vnd.openxmlformats-officedocument.wordprocessingml.document",
            StringComparison.OrdinalIgnoreCase);
    }

    /// <inheritdoc />
    public Task<KnowledgeBaseDecodedContent> DecodeAsync(
        Stream content,
        string contentType,
        CancellationToken ct = default)
    {
        ArgumentNullException.ThrowIfNull(content);
        ArgumentException.ThrowIfNullOrWhiteSpace(contentType);

        using WordprocessingDocument document = WordprocessingDocument.Open(content, false);
        Body body = document.MainDocumentPart?.Document?.Body
            ?? throw new InvalidDataException("The Word document body is missing.");
        List<KnowledgeBaseContentSection> sections = [];
        StringBuilder pageContent = new();
        int pageNumber = 1;

        foreach (Paragraph paragraph in body.Descendants<Paragraph>())
        {
            ct.ThrowIfCancellationRequested();
            if (paragraph.Descendants<LastRenderedPageBreak>().Any() && pageContent.Length > 0)
            {
                sections.Add(CreateSection(pageNumber, pageContent));
                pageNumber++;
                pageContent.Clear();
            }

            _ = pageContent.AppendLine(paragraph.InnerText);
        }

        sections.Add(CreateSection(pageNumber, pageContent));
        return Task.FromResult(new KnowledgeBaseDecodedContent
        {
            Sections = sections,
        });
    }

    private static KnowledgeBaseContentSection CreateSection(int pageNumber, StringBuilder content)
    {
        return new KnowledgeBaseContentSection
        {
            Number = pageNumber,
            Content = content.ToString().Replace("\r\n", "\n", StringComparison.Ordinal).Replace('\r', '\n'),
            SentencesAreComplete = true,
        };
    }
}