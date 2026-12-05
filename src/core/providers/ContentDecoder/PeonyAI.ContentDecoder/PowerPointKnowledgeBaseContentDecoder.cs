// Copyright (c) ShuaiHua Du. All rights reserved.

using System.Text;
using System.Globalization;
using DocumentFormat.OpenXml.Packaging;
using DocumentFormat.OpenXml.Presentation;
using DrawingText = DocumentFormat.OpenXml.Drawing.Text;

namespace PeonyAI.ContentDecoder;

/// <summary>
/// 将 PowerPoint Open XML 内容按可见幻灯片解码为文本分区。
/// </summary>
internal sealed class PowerPointKnowledgeBaseContentDecoder : IKnowledgeBaseContentDecoder
{
    private const string ContentType = "application/vnd.openxmlformats-officedocument.presentationml.presentation";

    /// <inheritdoc />
    public string ProviderName => KnowledgeBaseContentDecoderProviderNames.BuiltIn;

    /// <inheritdoc />
    public bool SupportsContentType(string contentType)
    {
        return contentType.StartsWith(ContentType, StringComparison.OrdinalIgnoreCase);
    }

    /// <inheritdoc />
    public Task<KnowledgeBaseDecodedContent> DecodeAsync(
        Stream content,
        string contentType,
        CancellationToken ct = default)
    {
        ArgumentNullException.ThrowIfNull(content);
        ArgumentException.ThrowIfNullOrWhiteSpace(contentType);

        using PresentationDocument document = PresentationDocument.Open(content, false);
        PresentationPart presentationPart = document.PresentationPart
            ?? throw new InvalidDataException("The PowerPoint presentation part is missing.");
        Presentation presentation = presentationPart.Presentation
            ?? throw new InvalidDataException("The PowerPoint presentation is missing.");
        SlideIdList slideIds = presentation.SlideIdList
            ?? throw new InvalidDataException("The PowerPoint slide list is missing.");
        List<KnowledgeBaseContentSection> sections = [];
        int slideNumber = 0;

        foreach (SlideId slideId in slideIds.Elements<SlideId>())
        {
            ct.ThrowIfCancellationRequested();
            slideNumber++;
            string relationshipId = slideId.RelationshipId?.Value
                ?? throw new InvalidDataException("A PowerPoint slide relationship is missing.");
            SlidePart slidePart = (SlidePart)presentationPart.GetPartById(relationshipId);
            Slide slide = slidePart.Slide
                ?? throw new InvalidDataException("The PowerPoint slide is missing.");
            bool isVisible = slide.Show?.Value ?? true;
            if (!isVisible)
            {
                continue;
            }

            string[] textParts =
                [.. slide.Descendants<DrawingText>()
                    .Select(text => text.Text)
                    .Where(text => !string.IsNullOrWhiteSpace(text))];
            if (textParts.Length == 0)
            {
                continue;
            }

            StringBuilder slideContent = new();
            _ = slideContent.Append("# Slide ").AppendLine(slideNumber.ToString(CultureInfo.InvariantCulture));
            _ = slideContent.AppendLine(string.Join(' ', textParts));
            sections.Add(new KnowledgeBaseContentSection
            {
                Number = slideNumber,
                Content = slideContent.ToString().Replace("\r\n", "\n", StringComparison.Ordinal).Replace('\r', '\n'),
                SentencesAreComplete = true,
            });
        }

        return Task.FromResult(new KnowledgeBaseDecodedContent { Sections = sections });
    }
}
