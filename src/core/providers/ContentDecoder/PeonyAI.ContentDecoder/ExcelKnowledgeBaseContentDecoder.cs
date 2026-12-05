// Copyright (c) ShuaiHua Du. All rights reserved.

using System.Text;
using ClosedXML.Excel;

namespace PeonyAI.ContentDecoder;

/// <summary>
/// 将 Excel Open XML 内容按工作表解码为文本分区。
/// </summary>
internal sealed class ExcelKnowledgeBaseContentDecoder : IKnowledgeBaseContentDecoder
{
    private const string ContentType = "application/vnd.openxmlformats-officedocument.spreadsheetml.sheet";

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

        using XLWorkbook workbook = new(content);
        List<KnowledgeBaseContentSection> sections = [];
        int worksheetNumber = 0;
        foreach (IXLWorksheet worksheet in workbook.Worksheets)
        {
            ct.ThrowIfCancellationRequested();
            worksheetNumber++;
            IXLRange? usedRange = worksheet.RangeUsed();
            if (usedRange is null)
            {
                continue;
            }

            StringBuilder worksheetContent = new();
            _ = worksheetContent.Append("# Worksheet ")
                .Append(worksheetNumber)
                .Append(": ")
                .AppendLine(worksheet.Name);
            foreach (IXLRangeRow row in usedRange.RowsUsed())
            {
                ct.ThrowIfCancellationRequested();
                IEnumerable<string> cells = row.Cells().Select(cell => EscapeCell(cell.GetFormattedString()));
                _ = worksheetContent.AppendLine(string.Join(',', cells));
            }

            sections.Add(new KnowledgeBaseContentSection
            {
                Number = worksheetNumber,
                Content = worksheetContent.ToString().Replace("\r\n", "\n", StringComparison.Ordinal).Replace('\r', '\n'),
                SentencesAreComplete = true,
            });
        }

        return Task.FromResult(new KnowledgeBaseDecodedContent { Sections = sections });
    }

    private static string EscapeCell(string value)
    {
        return $"\"{value.Replace("\"", "\"\"", StringComparison.Ordinal)}\"";
    }
}
