// Copyright (c) ShuaiHua Du. All rights reserved.

using System.Text;

namespace PeonyAI.ContentDecoder;

/// <summary>
/// 将纯文本和 Markdown 内容解码为单个文本分区。
/// </summary>
internal sealed class TextKnowledgeBaseContentDecoder : IKnowledgeBaseContentDecoder
{
    /// <inheritdoc />
    public string ProviderName => KnowledgeBaseContentDecoderProviderNames.BuiltIn;

    /// <inheritdoc />
    public bool SupportsContentType(string contentType)
    {
        return contentType.StartsWith("text/plain", StringComparison.OrdinalIgnoreCase)
            || contentType.StartsWith("text/markdown", StringComparison.OrdinalIgnoreCase)
            || contentType.StartsWith("application/octet-stream", StringComparison.OrdinalIgnoreCase);
    }

    /// <inheritdoc />
    public async Task<KnowledgeBaseDecodedContent> DecodeAsync(
        Stream content,
        string contentType,
        CancellationToken ct = default)
    {
        ArgumentNullException.ThrowIfNull(content);
        ArgumentException.ThrowIfNullOrWhiteSpace(contentType);

        using StreamReader reader = new(
            content,
            Encoding.UTF8,
            detectEncodingFromByteOrderMarks: true,
            leaveOpen: true);
        string text = await reader.ReadToEndAsync(ct).ConfigureAwait(false);

        return new KnowledgeBaseDecodedContent
        {
            Sections =
            [
                new KnowledgeBaseContentSection
                {
                    Number = 1,
                    Content = text,
                    SentencesAreComplete = true,
                },
            ],
        };
    }
}