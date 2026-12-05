// Copyright (c) ShuaiHua Du. All rights reserved.

namespace PeonyAI;

/// <summary>
/// 根据文档内容类型和显式路由选择 Decoder，并将内容解析为文本分区。
/// </summary>
/// <param name="decoders">当前进程注册的内容解码器。</param>
/// <param name="options">内容解码器路由配置。</param>
public sealed class KnowledgeBaseDocumentParser(
    IEnumerable<IKnowledgeBaseContentDecoder> decoders,
    IOptions<KnowledgeBaseContentDecoderOptions> options)
{
    /// <summary>
    /// 解码知识库文档。
    /// </summary>
    /// <param name="fileName">用于错误信息的文档文件名。</param>
    /// <param name="contentType">文档 MIME 内容类型。</param>
    /// <param name="content">待解码的内容流。</param>
    /// <param name="ct">取消令牌。</param>
    /// <returns>结构化的文档解码结果。</returns>
    public async Task<KnowledgeBaseDecodedContent> DecodeAsync(
        string fileName,
        string contentType,
        Stream content,
        CancellationToken ct)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(fileName);
        ArgumentException.ThrowIfNullOrWhiteSpace(contentType);
        ArgumentNullException.ThrowIfNull(content);

        try
        {
            string mediaType = NormalizeContentType(contentType);
            IReadOnlyList<IKnowledgeBaseContentDecoder> candidates =
                [.. decoders.Where(candidate => candidate.SupportsContentType(mediaType))];
            if (candidates.Count == 0)
            {
                throw new InvalidDataException($"Unsupported document content type: {contentType}");
            }

            string? configuredProvider = FindConfiguredProvider(options.Value.Routes, mediaType);
            IKnowledgeBaseContentDecoder decoder = configuredProvider is null
                ? candidates[^1]
                : candidates.LastOrDefault(candidate => string.Equals(
                    candidate.ProviderName,
                    configuredProvider,
                    StringComparison.OrdinalIgnoreCase))
                    ?? throw new InvalidDataException(
                        $"Content decoder Provider '{configuredProvider}' does not support content type '{mediaType}'.");

            return await decoder.DecodeAsync(content, mediaType, ct).ConfigureAwait(false);
        }
        catch (InvalidDataException)
        {
            throw;
        }
        catch (Exception exception) when (exception is not OperationCanceledException)
        {
            throw new InvalidDataException($"The document could not be parsed: {fileName}", exception);
        }
    }

    private static string? FindConfiguredProvider(
        IReadOnlyList<KnowledgeBaseContentDecoderRouteOptions> routes,
        string mediaType)
    {
        foreach (KnowledgeBaseContentDecoderRouteOptions route in routes)
        {
            if (string.Equals(NormalizeContentType(route.ContentType), mediaType, StringComparison.OrdinalIgnoreCase))
            {
                return route.Provider;
            }
        }

        return null;
    }

    private static string NormalizeContentType(string contentType)
    {
        int parameterSeparator = contentType.IndexOf(';', StringComparison.Ordinal);
        return (parameterSeparator >= 0 ? contentType[..parameterSeparator] : contentType).Trim();
    }
}
