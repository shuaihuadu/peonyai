// Copyright (c) ShuaiHua Du. All rights reserved.

using Azure;
using Azure.AI.DocumentIntelligence;

namespace PeonyAI.ContentDecoder.AzureDocumentIntelligence;

/// <summary>
/// 使用 Azure AI Document Intelligence 将文档解析为知识库文本分区。
/// </summary>
public sealed class AzureDocumentIntelligenceContentDecoder(
    DocumentIntelligenceClient client,
    string modelId) : IKnowledgeBaseContentDecoder
{
    private static readonly HashSet<string> supportedContentTypes = new(StringComparer.OrdinalIgnoreCase)
    {
        "application/pdf",
        "application/vnd.openxmlformats-officedocument.wordprocessingml.document",
        "image/bmp",
        "image/heif",
        "image/jpeg",
        "image/png",
        "image/tiff",
    };

    /// <inheritdoc />
    public string ProviderName => KnowledgeBaseContentDecoderProviderNames.AzureDocumentIntelligence;

    /// <inheritdoc />
    public bool SupportsContentType(string contentType)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(contentType);

        int parameterSeparator = contentType.IndexOf(';', StringComparison.Ordinal);
        string mediaType = parameterSeparator >= 0 ? contentType[..parameterSeparator] : contentType;
        return supportedContentTypes.Contains(mediaType.Trim());
    }

    /// <inheritdoc />
    public async Task<KnowledgeBaseDecodedContent> DecodeAsync(
        Stream content,
        string contentType,
        CancellationToken ct = default)
    {
        ArgumentNullException.ThrowIfNull(content);
        ArgumentException.ThrowIfNullOrWhiteSpace(contentType);

        if (!this.SupportsContentType(contentType))
        {
            throw new NotSupportedException(
                $"Content type '{contentType}' is not supported by Azure Document Intelligence content decoder.");
        }

        BinaryData document = await BinaryData.FromStreamAsync(content, ct).ConfigureAwait(false);

        try
        {
            Operation<AnalyzeResult> operation = await client.AnalyzeDocumentAsync(
                WaitUntil.Completed,
                modelId,
                document,
                ct).ConfigureAwait(false);
            return CreateResult(operation.Value);
        }
        catch (RequestFailedException exception) when (exception.Status == 400)
        {
            throw new InvalidDataException("The content is invalid or could not be decoded.", exception);
        }
    }

    internal static KnowledgeBaseDecodedContent CreateResult(AnalyzeResult result)
    {
        IReadOnlyList<KnowledgeBaseContentSection> sections = result.Pages.Count > 0
            ?
            [
                .. result.Pages.Select(page => new KnowledgeBaseContentSection
                {
                    Number = page.PageNumber,
                    Content = string.Join(Environment.NewLine, page.Lines.Select(line => line.Content)),
                    SentencesAreComplete = false,
                }),
            ]
            :
            [
                new KnowledgeBaseContentSection
                {
                    Number = 1,
                    Content = result.Content,
                    SentencesAreComplete = false,
                },
            ];

        return new KnowledgeBaseDecodedContent { Sections = sections };
    }
}
