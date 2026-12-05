// Copyright (c) ShuaiHua Du. All rights reserved.

using System.Diagnostics;

namespace PeonyAI;

/// <summary>
/// 提供知识库文档上传、查询和删除的默认业务实现。
/// </summary>
internal sealed class KnowledgeBaseDocumentService(
    IPersistenceProvider persistence,
    IFileStorageProvider fileStorage,
    IQueueProvider queue) : IKnowledgeBaseDocumentService
{
    internal const long MaxFileSizeBytes = 50 * 1024 * 1024;

    private const string StorageContainer = "knowledge-base";

    private static readonly Dictionary<string, string[]> allowedContentTypes =
        new(StringComparer.OrdinalIgnoreCase)
        {
            [".pdf"] = ["application/pdf"],
            [".docx"] = ["application/vnd.openxmlformats-officedocument.wordprocessingml.document"],
            [".xlsx"] = ["application/vnd.openxmlformats-officedocument.spreadsheetml.sheet"],
            [".pptx"] = ["application/vnd.openxmlformats-officedocument.presentationml.presentation"],
            [".md"] = ["text/markdown", "text/plain", "application/octet-stream"],
            [".txt"] = ["text/plain", "application/octet-stream"],
        };

    private readonly IKnowledgeBaseRepository _knowledgeBases = persistence.GetRepository<IKnowledgeBaseRepository>();
    private readonly IKnowledgeBaseDocumentRepository _documents = persistence.GetRepository<IKnowledgeBaseDocumentRepository>();

    /// <inheritdoc />
    public async Task<KnowledgeBaseDocument> UploadDocumentAsync(
        Guid knowledgeBaseId,
        Guid actorUserId,
        bool actorIsAdmin,
        string fileName,
        string contentType,
        long sizeBytes,
        Stream content,
        CancellationToken ct = default)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(fileName);
        ArgumentException.ThrowIfNullOrWhiteSpace(contentType);
        ArgumentNullException.ThrowIfNull(content);

        KnowledgeBase knowledgeBase = await this._knowledgeBases.GetKnowledgeBase(knowledgeBaseId, ct).ConfigureAwait(false);
        ValidateManagementPermission(knowledgeBase, actorUserId, actorIsAdmin);
        string extension = ValidateFile(fileName, contentType, sizeBytes);

        Guid documentId = Guid.CreateVersion7();
        string storageKey = $"{knowledgeBase.OwnerUserId:N}/{knowledgeBaseId:N}/{documentId:N}/original{extension}";
        FileMetadata metadata = new(contentType, new Dictionary<string, string>(StringComparer.Ordinal)
        {
            ["knowledgeBaseId"] = knowledgeBaseId.ToString("D"),
            ["documentId"] = documentId.ToString("D"),
            ["fileName"] = Path.GetFileName(fileName),
        });

        FileUploadResult upload = await fileStorage
            .UploadAsync(StorageContainer, storageKey, content, metadata, ct)
            .ConfigureAwait(false);
        DateTimeOffset now = DateTimeOffset.UtcNow;
        KnowledgeBaseDocument document = new()
        {
            Id = documentId,
            KnowledgeBaseId = knowledgeBaseId,
            OwnerUserId = knowledgeBase.OwnerUserId,
            FileName = Path.GetFileName(fileName),
            ContentType = contentType,
            SizeBytes = upload.SizeBytes,
            StorageContainer = upload.Container,
            StorageKey = upload.Key,
            ParseStatus = KnowledgeBaseDocumentParseStatus.Pending,
            CreatedTime = now,
            UpdatedTime = now,
        };

        bool persisted = false;
        try
        {
            document = await this._documents.AddDocument(document, ct).ConfigureAwait(false);
            persisted = true;
            MessageEnvelope<KnowledgeBaseDocumentParseRequest> message = new(
                Guid.CreateVersion7().ToString("N"),
                new KnowledgeBaseDocumentParseRequest(document.Id),
                now,
                0,
                Activity.Current?.Id);

            await queue.EnqueueAsync(KnowledgeBaseDocumentParseRequest.QueueName, message, ct).ConfigureAwait(false);

            return document;
        }
        catch
        {
            if (persisted)
            {
                await this._documents.DeleteDocument(document.Id, CancellationToken.None).ConfigureAwait(false);
            }

            await fileStorage.DeleteAsync(upload.Container, upload.Key, CancellationToken.None).ConfigureAwait(false);
            throw;
        }
    }

    /// <inheritdoc />
    public async Task<IReadOnlyList<KnowledgeBaseDocument>> ListDocumentsAsync(
        Guid knowledgeBaseId,
        CancellationToken ct = default)
    {
        _ = await this._knowledgeBases.GetKnowledgeBase(knowledgeBaseId, ct).ConfigureAwait(false);
        return await this._documents.ListDocumentsByKnowledgeBase(knowledgeBaseId, ct).ConfigureAwait(false);
    }

    /// <inheritdoc />
    public async Task<bool> DeleteDocumentAsync(
        Guid knowledgeBaseId,
        Guid documentId,
        Guid actorUserId,
        bool actorIsAdmin,
        CancellationToken ct = default)
    {
        KnowledgeBase knowledgeBase = await this._knowledgeBases.GetKnowledgeBase(knowledgeBaseId, ct).ConfigureAwait(false);
        ValidateManagementPermission(knowledgeBase, actorUserId, actorIsAdmin);
        KnowledgeBaseDocument document = await this._documents.GetDocument(documentId, ct).ConfigureAwait(false);
        if (document.KnowledgeBaseId != knowledgeBaseId)
        {
            throw new KeyNotFoundException(
                $"Knowledge base document '{documentId}' does not belong to knowledge base '{knowledgeBaseId}'.");
        }

        await fileStorage.DeleteAsync(document.StorageContainer, document.StorageKey, ct).ConfigureAwait(false);
        if (document.ExtractedTextStorageKey is not null)
        {
            await fileStorage.DeleteAsync(document.StorageContainer, document.ExtractedTextStorageKey, ct).ConfigureAwait(false);
        }

        return await this._documents.DeleteDocument(documentId, ct).ConfigureAwait(false);
    }

    private static string ValidateFile(string fileName, string contentType, long sizeBytes)
    {
        if (sizeBytes is <= 0 or > MaxFileSizeBytes)
        {
            throw new ArgumentOutOfRangeException(nameof(sizeBytes), sizeBytes, $"File size must be between 1 and {MaxFileSizeBytes} bytes.");
        }

        string extension = Path.GetExtension(fileName);
        if (!allowedContentTypes.TryGetValue(extension, out string[]? acceptedContentTypes)
            || !acceptedContentTypes.Contains(contentType, StringComparer.OrdinalIgnoreCase))
        {
            throw new ArgumentException($"File '{Path.GetFileName(fileName)}' is not a supported knowledge base document.", nameof(fileName));
        }

        return extension.ToLowerInvariant();
    }

    private static void ValidateManagementPermission(
        KnowledgeBase knowledgeBase,
        Guid actorUserId,
        bool actorIsAdmin)
    {
        if (!actorIsAdmin && knowledgeBase.OwnerUserId != actorUserId)
        {
            throw new UnauthorizedAccessException(
                $"User '{actorUserId}' cannot manage knowledge base '{knowledgeBase.Id}'.");
        }
    }
}
