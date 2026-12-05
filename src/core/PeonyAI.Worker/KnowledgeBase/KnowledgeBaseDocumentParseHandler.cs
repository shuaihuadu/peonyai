// Copyright (c) ShuaiHua Du. All rights reserved.

using System.Text;

namespace PeonyAI.Worker.KnowledgeBase;

internal sealed class KnowledgeBaseDocumentParseHandler(
    IPersistenceProvider persistenceProvider,
    IFileStorageProvider fileStorageProvider,
    KnowledgeBaseDocumentParser parser,
    TimeProvider timeProvider,
    ILogger<KnowledgeBaseDocumentParseHandler> logger)
{
    public async Task HandleAsync(Guid documentId, CancellationToken ct)
    {
        IKnowledgeBaseDocumentRepository repository = persistenceProvider.GetRepository<IKnowledgeBaseDocumentRepository>();
        KnowledgeBaseDocument document;

        try
        {
            document = await repository.GetDocument(documentId, ct).ConfigureAwait(false);
        }
        catch (KeyNotFoundException)
        {
            return;
        }

        if (document.ParseStatus == KnowledgeBaseDocumentParseStatus.Succeeded)
        {
            return;
        }

        DateTimeOffset processingTime = timeProvider.GetUtcNow();
        bool exists = await repository.UpdateDocument(document with
        {
            ParseStatus = KnowledgeBaseDocumentParseStatus.Processing,
            FailureReason = null,
            UpdatedTime = processingTime,
        }, ct).ConfigureAwait(false);

        if (!exists)
        {
            return;
        }

        string extractedTextStorageKey = $"{document.StorageKey}.txt";

        try
        {
            await using FileDownloadResponse download = await fileStorageProvider
                .DownloadAsync(document.StorageContainer, document.StorageKey, ct)
                .ConfigureAwait(false);
            KnowledgeBaseDecodedContent decodedContent = await parser
                .DecodeAsync(document.FileName, document.ContentType, download.Content, ct)
                .ConfigureAwait(false);
            string extractedText = string.Join(
                "\n\n",
                decodedContent.Sections
                    .Select(section => section.Content.Trim())
                    .Where(section => !string.IsNullOrEmpty(section)));
            await using MemoryStream extractedContent = new(Encoding.UTF8.GetBytes(extractedText));
            _ = await fileStorageProvider.UploadAsync(
                document.StorageContainer,
                extractedTextStorageKey,
                extractedContent,
                new FileMetadata("text/plain; charset=utf-8"),
                ct).ConfigureAwait(false);

            bool completed = await repository.UpdateDocument(document with
            {
                ExtractedTextStorageKey = extractedTextStorageKey,
                ParseStatus = KnowledgeBaseDocumentParseStatus.Succeeded,
                FailureReason = null,
                UpdatedTime = timeProvider.GetUtcNow(),
            }, ct).ConfigureAwait(false);

            if (!completed)
            {
                await fileStorageProvider.DeleteAsync(document.StorageContainer, extractedTextStorageKey, ct).ConfigureAwait(false);
            }
        }
        catch (InvalidDataException exception)
        {
            logger.LogWarning(exception, "Knowledge base document {DocumentId} could not be parsed.", documentId);
            string failureReason = exception.Message.Length <= 2000 ? exception.Message : exception.Message[..2000];
            _ = await repository.UpdateDocument(document with
            {
                ParseStatus = KnowledgeBaseDocumentParseStatus.Failed,
                FailureReason = failureReason,
                UpdatedTime = timeProvider.GetUtcNow(),
            }, ct).ConfigureAwait(false);
        }
    }
}
