// Copyright (c) ShuaiHua Du. All rights reserved.

using Azure.AI.DocumentIntelligence;
using PeonyAI.ContentDecoder;
using PeonyAI.ContentDecoder.AzureDocumentIntelligence;

namespace PeonyAI.Providers.Contract;

/// <summary>
/// 验证 Azure AI Document Intelligence 内容解码器的注册与结构化输出。
/// </summary>
[TestClass]
public sealed class AzureDocumentIntelligenceContentDecoderTests
{
    /// <summary>
    /// 验证 Azure 内容解码器使用独立配置注册，并覆盖内置 PDF 解码器。
    /// </summary>
    [TestMethod]
    public void UseAzureDocumentIntelligenceContentDecoder_WithConfiguration_RegistersDecoderLast()
    {
        // Arrange
        Dictionary<string, string?> settings = new()
        {
            ["PeonyAI:ContentDecoder:AzureDocumentIntelligence:Endpoint"] =
                "https://decoder.example.cognitiveservices.azure.com",
            ["PeonyAI:ContentDecoder:AzureDocumentIntelligence:ApiKey"] = "decoder-api-key",
        };
        IConfiguration configuration = new ConfigurationBuilder()
            .AddInMemoryCollection(settings)
            .Build();
        ServiceCollection services = new();
        IPeonyAIBuilder builder = services.AddPeonyAI(configuration);
        _ = builder.UseKnowledgeBaseContentDecoders();
        _ = builder.UseAzureDocumentIntelligenceContentDecoder();
        using ServiceProvider serviceProvider = services.BuildServiceProvider();

        // Act
        IReadOnlyList<IKnowledgeBaseContentDecoder> decoders =
            [.. serviceProvider.GetServices<IKnowledgeBaseContentDecoder>()];
        IKnowledgeBaseContentDecoder selectedPdfDecoder = decoders
            .Last(candidate => candidate.SupportsContentType("application/pdf"));

        // Assert
        Assert.IsInstanceOfType<AzureDocumentIntelligenceContentDecoder>(selectedPdfDecoder);
        Assert.AreEqual(
            KnowledgeBaseContentDecoderProviderNames.AzureDocumentIntelligence,
            selectedPdfDecoder.ProviderName);
        Assert.IsTrue(selectedPdfDecoder.SupportsContentType(
            "application/vnd.openxmlformats-officedocument.wordprocessingml.document"));
        Assert.IsFalse(selectedPdfDecoder.SupportsContentType("text/plain"));
        Assert.IsNull(serviceProvider.GetService<DocumentIntelligenceClient>());
    }

    /// <summary>
    /// 验证 Azure 文档页按页码和文本行顺序映射为知识库分区。
    /// </summary>
    [TestMethod]
    public void CreateResult_WithDocumentPages_PreservesPageAndLineOrder()
    {
        // Arrange
        DocumentLine firstLine = DocumentIntelligenceModelFactory.DocumentLine(content: "First line");
        DocumentLine secondLine = DocumentIntelligenceModelFactory.DocumentLine(content: "Second line");
        DocumentPage page = DocumentIntelligenceModelFactory.DocumentPage(
            pageNumber: 2,
            lines: [firstLine, secondLine]);
        AnalyzeResult analyzeResult = DocumentIntelligenceModelFactory.AnalyzeResult(
            content: "First line\nSecond line",
            pages: [page]);

        // Act
        KnowledgeBaseDecodedContent result = AzureDocumentIntelligenceContentDecoder.CreateResult(analyzeResult);

        // Assert
        Assert.HasCount(1, result.Sections);
        Assert.AreEqual(2, result.Sections[0].Number);
        Assert.AreEqual($"First line{Environment.NewLine}Second line", result.Sections[0].Content);
        Assert.IsFalse(result.Sections[0].SentencesAreComplete);
    }
}
