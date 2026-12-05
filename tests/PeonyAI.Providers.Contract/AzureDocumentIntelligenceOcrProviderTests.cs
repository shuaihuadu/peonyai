// Copyright (c) ShuaiHua Du. All rights reserved.

using Azure.AI.DocumentIntelligence;
using PeonyAI.Ocr.AzureDocumentIntelligence;

namespace PeonyAI.Providers.Contract;

/// <summary>
/// 验证 Azure AI Document Intelligence OCR Provider 的注册与输入契约。
/// </summary>
[TestClass]
public sealed class AzureDocumentIntelligenceOcrProviderTests
{
    /// <summary>
    /// 验证无参 Builder DSL 从 PeonyAI OCR 配置节注册 Provider。
    /// </summary>
    [TestMethod]
    public void UseAzureDocumentIntelligenceOcr_WithConfiguration_RegistersProvider()
    {
        // Arrange
        Dictionary<string, string?> settings = new()
        {
            ["PeonyAI:Ocr:Endpoint"] = "https://example.cognitiveservices.azure.com",
            ["PeonyAI:Ocr:ApiKey"] = "test-api-key",
        };
        IConfiguration configuration = new ConfigurationBuilder()
            .AddInMemoryCollection(settings)
            .Build();
        ServiceCollection services = new();
        IPeonyAIBuilder builder = services.AddPeonyAI(configuration);
        _ = builder.UseAzureDocumentIntelligenceOcr();
        using ServiceProvider serviceProvider = services.BuildServiceProvider();

        // Act
        IOcrProvider provider = serviceProvider.GetRequiredService<IOcrProvider>();

        // Assert
        Assert.IsInstanceOfType<AzureDocumentIntelligenceOcrProvider>(provider);
        Assert.IsEmpty(serviceProvider.GetServices<IKnowledgeBaseContentDecoder>());
    }

    /// <summary>
    /// 验证 Azure 文档页按页码和文本行顺序映射为通用 OCR 结果。
    /// </summary>
    [TestMethod]
    public void CreateResult_WithDocumentPages_PreservesPageAndLineOrder()
    {
        // Arrange
        DocumentLine firstLine = DocumentIntelligenceModelFactory.DocumentLine(content: "First line");
        DocumentLine secondLine = DocumentIntelligenceModelFactory.DocumentLine(content: "Second line");
        DocumentPage secondPage = DocumentIntelligenceModelFactory.DocumentPage(
            pageNumber: 2,
            lines: [firstLine, secondLine]);
        DocumentPage thirdPage = DocumentIntelligenceModelFactory.DocumentPage(pageNumber: 3, lines: []);

        // Act
        OcrResult result = AzureDocumentIntelligenceOcrProvider.CreateResult([secondPage, thirdPage]);

        // Assert
        Assert.AreEqual(2, result.Pages.Count);
        Assert.AreEqual(2, result.Pages[0].PageNumber);
        Assert.AreEqual($"First line{Environment.NewLine}Second line", result.Pages[0].Content);
        Assert.AreEqual(3, result.Pages[1].PageNumber);
        Assert.AreEqual(string.Empty, result.Pages[1].Content);
    }

    /// <summary>
    /// 验证 Builder DSL 注册 Azure AI Document Intelligence OCR Provider。
    /// </summary>
    [TestMethod]
    public void UseAzureDocumentIntelligenceOcr_RegistersProvider()
    {
        // Arrange
        ServiceCollection services = new();
        IPeonyAIBuilder builder = services.AddPeonyAI(new ConfigurationBuilder().Build());
        _ = builder.UseAzureDocumentIntelligenceOcr(
            new Uri("https://example.cognitiveservices.azure.com"),
            "test-api-key");
        using ServiceProvider serviceProvider = services.BuildServiceProvider();

        // Act
        IOcrProvider provider = serviceProvider.GetRequiredService<IOcrProvider>();

        // Assert
        Assert.IsInstanceOfType<AzureDocumentIntelligenceOcrProvider>(provider);
    }

    /// <summary>
    /// 验证不支持的 MIME 类型在调用远程服务前被拒绝。
    /// </summary>
    [TestMethod]
    public async Task RecognizeTextAsync_WithUnsupportedContentType_ThrowsNotSupportedExceptionAsync()
    {
        // Arrange
        ServiceCollection services = new();
        IPeonyAIBuilder builder = services.AddPeonyAI(new ConfigurationBuilder().Build());
        _ = builder.UseAzureDocumentIntelligenceOcr(
            new Uri("https://example.cognitiveservices.azure.com"),
            "test-api-key");
        using ServiceProvider serviceProvider = services.BuildServiceProvider();
        IOcrProvider provider = serviceProvider.GetRequiredService<IOcrProvider>();
        await using MemoryStream content = new([1, 2, 3]);

        // Act
        Task<OcrResult> action = provider.RecognizeTextAsync(content, "text/plain; charset=utf-8");

        // Assert
        NotSupportedException exception = await Assert.ThrowsExactlyAsync<NotSupportedException>(() => action);
        StringAssert.Contains(exception.Message, "text/plain");
    }

}
