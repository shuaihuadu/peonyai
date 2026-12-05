// Copyright (c) ShuaiHua Du. All rights reserved.

using System.Text;
using DocumentFormat.OpenXml;
using DocumentFormat.OpenXml.Packaging;
using DocumentFormat.OpenXml.Presentation;
using DocumentFormat.OpenXml.Wordprocessing;
using PeonyAI.ContentDecoder;
using Drawing = DocumentFormat.OpenXml.Drawing;

namespace PeonyAI.Providers.Contract;

/// <summary>
/// 验证默认知识库内容解码器的注册、格式匹配与结构化输出契约。
/// </summary>
[TestClass]
public sealed class KnowledgeBaseContentDecoderTests
{
    /// <summary>
    /// 验证默认 Builder 注册文本、PDF、Word、Excel 和 PowerPoint 解码器。
    /// </summary>
    [TestMethod]
    public void UseKnowledgeBaseContentDecoders_RegistersExpectedDecoders()
    {
        // Arrange
        using ServiceProvider provider = BuildServiceProvider();

        // Act
        IReadOnlyList<IKnowledgeBaseContentDecoder> decoders =
            [.. provider.GetServices<IKnowledgeBaseContentDecoder>()];

        // Assert
        Assert.AreEqual(5, decoders.Count);
        Assert.AreEqual(1, decoders.Count(decoder => decoder.SupportsContentType("text/plain; charset=utf-8")));
        Assert.AreEqual(1, decoders.Count(decoder => decoder.SupportsContentType("application/pdf")));
        Assert.AreEqual(
            1,
            decoders.Count(decoder => decoder.SupportsContentType(
                "application/vnd.openxmlformats-officedocument.wordprocessingml.document")));
        Assert.AreEqual(
            1,
            decoders.Count(decoder => decoder.SupportsContentType(
                "application/vnd.openxmlformats-officedocument.spreadsheetml.sheet")));
        Assert.AreEqual(
            1,
            decoders.Count(decoder => decoder.SupportsContentType(
                "application/vnd.openxmlformats-officedocument.presentationml.presentation")));
    }

    /// <summary>
    /// 验证文本解码器返回保留原始内容的单个完整分区。
    /// </summary>
    [TestMethod]
    public async Task DecodeAsync_WithPlainText_ReturnsSingleSectionAsync()
    {
        // Arrange
        using ServiceProvider provider = BuildServiceProvider();
        IKnowledgeBaseContentDecoder decoder = provider
            .GetServices<IKnowledgeBaseContentDecoder>()
            .Single(candidate => candidate.SupportsContentType("text/plain"));
        await using MemoryStream content = new(Encoding.UTF8.GetBytes("First line\nSecond line"));

        // Act
        KnowledgeBaseDecodedContent result = await decoder.DecodeAsync(content, "text/plain");

        // Assert
        Assert.AreEqual(1, result.Sections.Count);
        Assert.AreEqual(1, result.Sections[0].Number);
        Assert.AreEqual("First line\nSecond line", result.Sections[0].Content);
        Assert.IsTrue(result.Sections[0].SentencesAreComplete);
    }

    /// <summary>
    /// 验证 Word 解码器通过端口返回结构化文本分区。
    /// </summary>
    [TestMethod]
    public async Task DecodeAsync_WithWordDocument_ReturnsStructuredContentAsync()
    {
        // Arrange
        using ServiceProvider provider = BuildServiceProvider();
        const string ContentType = "application/vnd.openxmlformats-officedocument.wordprocessingml.document";
        IKnowledgeBaseContentDecoder decoder = provider
            .GetServices<IKnowledgeBaseContentDecoder>()
            .Single(candidate => candidate.SupportsContentType(ContentType));
        await using MemoryStream content = CreateWordDocument("Knowledge base content");

        // Act
        KnowledgeBaseDecodedContent result = await decoder.DecodeAsync(content, ContentType);

        // Assert
        Assert.AreEqual(1, result.Sections.Count);
        Assert.AreEqual(1, result.Sections[0].Number);
        StringAssert.Contains(result.Sections[0].Content, "Knowledge base content");
        Assert.IsTrue(result.Sections[0].SentencesAreComplete);
    }

    /// <summary>
    /// 验证 Excel 解码器按工作表返回结构化文本分区。
    /// </summary>
    [TestMethod]
    public async Task DecodeAsync_WithExcelWorkbook_ReturnsWorksheetSectionsAsync()
    {
        // Arrange
        using ServiceProvider provider = BuildServiceProvider();
        const string ContentType = "application/vnd.openxmlformats-officedocument.spreadsheetml.sheet";
        IKnowledgeBaseContentDecoder decoder = provider
            .GetServices<IKnowledgeBaseContentDecoder>()
            .Single(candidate => candidate.SupportsContentType(ContentType));
        await using MemoryStream content = CreateExcelWorkbook();

        // Act
        KnowledgeBaseDecodedContent result = await decoder.DecodeAsync(content, ContentType);

        // Assert
        Assert.HasCount(2, result.Sections);
        StringAssert.Contains(result.Sections[0].Content, "# Worksheet 1: Products");
        StringAssert.Contains(result.Sections[0].Content, "\"Name\",\"Price\"");
        StringAssert.Contains(result.Sections[0].Content, "\"Notebook\",\"12.5\"");
        StringAssert.Contains(result.Sections[1].Content, "# Worksheet 2: Regions");
        Assert.IsTrue(result.Sections.All(section => section.SentencesAreComplete));
    }

    /// <summary>
    /// 验证 PowerPoint 解码器按幻灯片返回结构化文本分区。
    /// </summary>
    [TestMethod]
    public async Task DecodeAsync_WithPowerPointPresentation_ReturnsSlideSectionsAsync()
    {
        // Arrange
        using ServiceProvider provider = BuildServiceProvider();
        const string ContentType = "application/vnd.openxmlformats-officedocument.presentationml.presentation";
        IKnowledgeBaseContentDecoder decoder = provider
            .GetServices<IKnowledgeBaseContentDecoder>()
            .Single(candidate => candidate.SupportsContentType(ContentType));
        await using MemoryStream content = CreatePowerPointPresentation("Quarterly review");

        // Act
        KnowledgeBaseDecodedContent result = await decoder.DecodeAsync(content, ContentType);

        // Assert
        Assert.HasCount(1, result.Sections);
        Assert.AreEqual(1, result.Sections[0].Number);
        StringAssert.Contains(result.Sections[0].Content, "# Slide 1");
        StringAssert.Contains(result.Sections[0].Content, "Quarterly review");
        Assert.IsTrue(result.Sections[0].SentencesAreComplete);
    }

    private static ServiceProvider BuildServiceProvider()
    {
        ServiceCollection services = new();
        IPeonyAIBuilder builder = services.AddPeonyAI(new ConfigurationBuilder().Build());
        _ = builder.UseKnowledgeBaseContentDecoders();
        return services.BuildServiceProvider();
    }

    private static MemoryStream CreateWordDocument(string text)
    {
        MemoryStream content = new();
        using (WordprocessingDocument document = WordprocessingDocument.Create(
            content,
            WordprocessingDocumentType.Document,
            autoSave: true))
        {
            MainDocumentPart mainPart = document.AddMainDocumentPart();
            mainPart.Document = new Document(
                new Body(
                    new Paragraph(
                        new Run(
                            new DocumentFormat.OpenXml.Wordprocessing.Text(text)))));
        }

        content.Position = 0;
        return content;
    }

    private static MemoryStream CreateExcelWorkbook()
    {
        MemoryStream content = new();
        using (ClosedXML.Excel.XLWorkbook workbook = new())
        {
            ClosedXML.Excel.IXLWorksheet products = workbook.Worksheets.Add("Products");
            products.Cell(1, 1).Value = "Name";
            products.Cell(1, 2).Value = "Price";
            products.Cell(2, 1).Value = "Notebook";
            products.Cell(2, 2).Value = 12.5;
            ClosedXML.Excel.IXLWorksheet regions = workbook.Worksheets.Add("Regions");
            regions.Cell(1, 1).Value = "North";
            workbook.SaveAs(content);
        }

        content.Position = 0;
        return content;
    }

    private static MemoryStream CreatePowerPointPresentation(string text)
    {
        MemoryStream content = new();
        using (PresentationDocument document = PresentationDocument.Create(
            content,
            PresentationDocumentType.Presentation,
            autoSave: true))
        {
            PresentationPart presentationPart = document.AddPresentationPart();
            SlidePart slidePart = presentationPart.AddNewPart<SlidePart>();
            slidePart.Slide = new Slide(
                new CommonSlideData(
                    new ShapeTree(
                        new Shape(
                            new TextBody(
                                new Drawing.BodyProperties(),
                                new Drawing.ListStyle(),
                                new Drawing.Paragraph(
                                    new Drawing.Run(
                                        new Drawing.Text(text))))))));
            string relationshipId = presentationPart.GetIdOfPart(slidePart);
            presentationPart.Presentation = new Presentation(
                new SlideIdList(
                    new SlideId
                    {
                        Id = 256U,
                        RelationshipId = relationshipId,
                    }));
        }

        content.Position = 0;
        return content;
    }
}
