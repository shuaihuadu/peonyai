// Copyright (c) ShuaiHua Du. All rights reserved.

using Microsoft.Extensions.Options;

namespace PeonyAI.Core.Tests.KnowledgeBase;

/// <summary>
/// 验证知识库文档 Decoder 的 MIME 路由规则。
/// </summary>
[TestClass]
public sealed class KnowledgeBaseDocumentParserTests
{
    /// <summary>
    /// 验证显式路由优先选择指定 Provider，而不依赖注册顺序。
    /// </summary>
    [TestMethod]
    public async Task DecodeAsync_WithExplicitRoute_SelectsConfiguredProviderAsync()
    {
        // Arrange
        RecordingDecoder azureDecoder = new("AzureDocumentIntelligence", "application/pdf", "azure");
        RecordingDecoder builtInDecoder = new("BuiltIn", "application/pdf", "built-in");
        KnowledgeBaseContentDecoderOptions options = new()
        {
            Routes =
            [
                new KnowledgeBaseContentDecoderRouteOptions
                {
                    ContentType = "application/pdf",
                    Provider = "AzureDocumentIntelligence",
                },
            ],
        };
        KnowledgeBaseDocumentParser parser = new(
            [azureDecoder, builtInDecoder],
            Options.Create(options));
        await using MemoryStream content = new([1]);

        // Act
        KnowledgeBaseDecodedContent result = await parser.DecodeAsync(
            "document.pdf",
            "application/pdf; charset=binary",
            content,
            CancellationToken.None);

        // Assert
        Assert.AreEqual("azure", result.Sections.Single().Content);
        Assert.AreEqual(1, azureDecoder.DecodeCount);
        Assert.AreEqual(0, builtInDecoder.DecodeCount);
    }

    /// <summary>
    /// 验证未配置路由时保持最后注册的兼容选择行为。
    /// </summary>
    [TestMethod]
    public async Task DecodeAsync_WithoutExplicitRoute_SelectsLastSupportingDecoderAsync()
    {
        // Arrange
        RecordingDecoder firstDecoder = new("First", "application/pdf", "first");
        RecordingDecoder lastDecoder = new("Last", "application/pdf", "last");
        KnowledgeBaseDocumentParser parser = new(
            [firstDecoder, lastDecoder],
            Options.Create(new KnowledgeBaseContentDecoderOptions()));
        await using MemoryStream content = new([1]);

        // Act
        KnowledgeBaseDecodedContent result = await parser.DecodeAsync(
            "document.pdf",
            "application/pdf",
            content,
            CancellationToken.None);

        // Assert
        Assert.AreEqual("last", result.Sections.Single().Content);
        Assert.AreEqual(0, firstDecoder.DecodeCount);
        Assert.AreEqual(1, lastDecoder.DecodeCount);
    }

    /// <summary>
    /// 验证配置的 Provider 不支持目标 MIME 时明确拒绝解析。
    /// </summary>
    [TestMethod]
    public async Task DecodeAsync_WithInvalidRoute_ThrowsInvalidDataExceptionAsync()
    {
        // Arrange
        RecordingDecoder builtInDecoder = new("BuiltIn", "application/pdf", "built-in");
        KnowledgeBaseContentDecoderOptions options = new()
        {
            Routes =
            [
                new KnowledgeBaseContentDecoderRouteOptions
                {
                    ContentType = "application/pdf",
                    Provider = "Missing",
                },
            ],
        };
        KnowledgeBaseDocumentParser parser = new(
            [builtInDecoder],
            Options.Create(options));
        await using MemoryStream content = new([1]);

        // Act
        Task ActAsync() => parser.DecodeAsync(
            "document.pdf",
            "application/pdf",
            content,
            CancellationToken.None);

        // Assert
        InvalidDataException exception = await Assert.ThrowsExactlyAsync<InvalidDataException>(ActAsync);
        StringAssert.Contains(exception.Message, "Missing");
        Assert.AreEqual(0, builtInDecoder.DecodeCount);
    }

    private sealed class RecordingDecoder(
        string providerName,
        string supportedContentType,
        string resultContent) : IKnowledgeBaseContentDecoder
    {
        public string ProviderName => providerName;

        public int DecodeCount { get; private set; }

        public bool SupportsContentType(string contentType) =>
            string.Equals(contentType, supportedContentType, StringComparison.OrdinalIgnoreCase);

        public Task<KnowledgeBaseDecodedContent> DecodeAsync(
            Stream content,
            string contentType,
            CancellationToken ct = default)
        {
            this.DecodeCount++;
            return Task.FromResult(new KnowledgeBaseDecodedContent
            {
                Sections =
                [
                    new KnowledgeBaseContentSection
                    {
                        Number = 1,
                        Content = resultContent,
                        SentencesAreComplete = true,
                    },
                ],
            });
        }
    }
}
