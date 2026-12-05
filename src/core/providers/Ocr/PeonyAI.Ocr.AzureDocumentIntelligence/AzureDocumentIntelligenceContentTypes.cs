// Copyright (c) ShuaiHua Du. All rights reserved.

namespace PeonyAI.Ocr.AzureDocumentIntelligence;

internal static class AzureDocumentIntelligenceContentTypes
{
    private static readonly HashSet<string> supportedContentTypes = new(StringComparer.OrdinalIgnoreCase)
    {
        "application/pdf",
        "image/bmp",
        "image/heif",
        "image/jpeg",
        "image/png",
        "image/tiff",
    };

    internal static bool IsSupported(string contentType)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(contentType);

        int parameterSeparator = contentType.IndexOf(';', StringComparison.Ordinal);
        string mediaType = parameterSeparator >= 0 ? contentType[..parameterSeparator] : contentType;
        return supportedContentTypes.Contains(mediaType.Trim());
    }
}