// Copyright (c) ShuaiHua Du. All rights reserved.

using System.Runtime.CompilerServices;

namespace PeonyAI.Core.Tests.KnowledgeBase;

/// <summary>
/// 验证知识库文档上传的权限、状态与补偿行为。
/// </summary>
[TestClass]
public sealed class KnowledgeBaseDocumentServiceTests
{
    /// <summary>
    /// 验证支持的文档上传后以待解析状态持久化并投递一次解析消息。
    /// </summary>
    [TestMethod]
    public async Task UploadDocumentAsync_WithSupportedFile_PersistsPendingDocumentAndEnqueuesAsync()
    {
        // Arrange
        Guid ownerUserId = Guid.CreateVersion7();
        global::PeonyAI.KnowledgeBase knowledgeBase = CreateKnowledgeBase(ownerUserId);
        InMemoryKnowledgeBaseDocumentRepository documents = new();
        RecordingFileStorage fileStorage = new();
        RecordingQueue queue = new();
        KnowledgeBaseDocumentService service = CreateService(knowledgeBase, documents, fileStorage, queue);
        await using MemoryStream content = new("# Product guide"u8.ToArray());

        // Act
        KnowledgeBaseDocument result = await service.UploadDocumentAsync(
            knowledgeBase.Id,
            ownerUserId,
            actorIsAdmin: false,
            "guide.md",
            "text/markdown",
            content.Length,
            content);

        // Assert
        Assert.AreEqual(KnowledgeBaseDocumentParseStatus.Pending, result.ParseStatus);
        Assert.AreEqual(1, documents.Count);
        Assert.AreEqual(1, queue.EnqueueCount);
        Assert.AreEqual(result.Id, queue.LastPayload?.DocumentId);
        Assert.IsTrue(fileStorage.Exists(result.StorageContainer, result.StorageKey));
    }

    /// <summary>
    /// 验证受支持的 Excel 与 PowerPoint 文件可以进入后台解析队列。
    /// </summary>
    /// <param name="fileName">待上传的 Office 文件名。</param>
    /// <param name="contentType">待上传文件的标准 MIME 内容类型。</param>
    [TestMethod]
    [DataRow("workbook.xlsx", "application/vnd.openxmlformats-officedocument.spreadsheetml.sheet")]
    [DataRow("slides.pptx", "application/vnd.openxmlformats-officedocument.presentationml.presentation")]
    public async Task UploadDocumentAsync_WithSupportedOfficeFile_EnqueuesParseAsync(
        string fileName,
        string contentType)
    {
        // Arrange
        Guid ownerUserId = Guid.CreateVersion7();
        global::PeonyAI.KnowledgeBase knowledgeBase = CreateKnowledgeBase(ownerUserId);
        InMemoryKnowledgeBaseDocumentRepository documents = new();
        RecordingFileStorage fileStorage = new();
        RecordingQueue queue = new();
        KnowledgeBaseDocumentService service = CreateService(knowledgeBase, documents, fileStorage, queue);
        await using MemoryStream content = new([1, 2, 3]);

        // Act
        KnowledgeBaseDocument result = await service.UploadDocumentAsync(
            knowledgeBase.Id,
            ownerUserId,
            actorIsAdmin: false,
            fileName,
            contentType,
            content.Length,
            content);

        // Assert
        Assert.AreEqual(KnowledgeBaseDocumentParseStatus.Pending, result.ParseStatus);
        Assert.AreEqual(contentType, result.ContentType);
        Assert.AreEqual(1, documents.Count);
        Assert.AreEqual(1, queue.EnqueueCount);
    }

    /// <summary>
    /// 验证不在白名单中的文件会在写入存储前被拒绝。
    /// </summary>
    [TestMethod]
    public async Task UploadDocumentAsync_WithUnsupportedFile_ThrowsBeforeUploadAsync()
    {
        // Arrange
        Guid ownerUserId = Guid.CreateVersion7();
        global::PeonyAI.KnowledgeBase knowledgeBase = CreateKnowledgeBase(ownerUserId);
        RecordingFileStorage fileStorage = new();
        KnowledgeBaseDocumentService service = CreateService(
            knowledgeBase,
            new InMemoryKnowledgeBaseDocumentRepository(),
            fileStorage,
            new RecordingQueue());
        await using MemoryStream content = new("bad"u8.ToArray());

        // Act
        Task ActAsync() => service.UploadDocumentAsync(
            knowledgeBase.Id,
            ownerUserId,
            actorIsAdmin: false,
            "payload.exe",
            "application/octet-stream",
            content.Length,
            content);

        // Assert
        await Assert.ThrowsAsync<ArgumentException>(ActAsync);
        Assert.AreEqual(0, fileStorage.UploadCount);
    }

    /// <summary>
    /// 验证解析消息投递失败时删除已写入的文档记录和原始文件。
    /// </summary>
    [TestMethod]
    public async Task UploadDocumentAsync_WhenEnqueueFails_CompensatesDocumentAndFileAsync()
    {
        // Arrange
        Guid ownerUserId = Guid.CreateVersion7();
        global::PeonyAI.KnowledgeBase knowledgeBase = CreateKnowledgeBase(ownerUserId);
        InMemoryKnowledgeBaseDocumentRepository documents = new();
        RecordingFileStorage fileStorage = new();
        RecordingQueue queue = new() { EnqueueException = new IOException("Queue unavailable.") };
        KnowledgeBaseDocumentService service = CreateService(knowledgeBase, documents, fileStorage, queue);
        await using MemoryStream content = new("hello"u8.ToArray());

        // Act
        Task ActAsync() => service.UploadDocumentAsync(
            knowledgeBase.Id,
            ownerUserId,
            actorIsAdmin: false,
            "notes.txt",
            "text/plain",
            content.Length,
            content);

        // Assert
        await Assert.ThrowsAsync<IOException>(ActAsync);
        Assert.AreEqual(0, documents.Count);
        Assert.AreEqual(0, fileStorage.StoredCount);
    }

    /// <summary>
    /// 验证通过错误的父知识库路径删除文档时不会删除记录或文件。
    /// </summary>
    [TestMethod]
    public async Task DeleteDocumentAsync_WithDifferentKnowledgeBaseId_RejectsDeleteAsync()
    {
        // Arrange
        Guid ownerUserId = Guid.CreateVersion7();
        global::PeonyAI.KnowledgeBase knowledgeBase = CreateKnowledgeBase(ownerUserId);
        global::PeonyAI.KnowledgeBase otherKnowledgeBase = CreateKnowledgeBase(ownerUserId);
        InMemoryKnowledgeBaseDocumentRepository documents = new();
        RecordingFileStorage fileStorage = new();
        KnowledgeBaseDocumentService service = CreateService(
            knowledgeBase,
            documents,
            fileStorage,
            new RecordingQueue(),
            otherKnowledgeBase);
        await using MemoryStream content = new("hello"u8.ToArray());
        KnowledgeBaseDocument uploaded = await service.UploadDocumentAsync(
            knowledgeBase.Id,
            ownerUserId,
            actorIsAdmin: false,
            "notes.txt",
            "text/plain",
            content.Length,
            content);

        // Act
        Task ActAsync() => service.DeleteDocumentAsync(
            otherKnowledgeBase.Id,
            uploaded.Id,
            ownerUserId,
            actorIsAdmin: false);

        // Assert
        await Assert.ThrowsExactlyAsync<KeyNotFoundException>(ActAsync);
        Assert.AreEqual(1, documents.Count);
        Assert.IsTrue(fileStorage.Exists(uploaded.StorageContainer, uploaded.StorageKey));
    }

    private static KnowledgeBaseDocumentService CreateService(
        global::PeonyAI.KnowledgeBase knowledgeBase,
        IKnowledgeBaseDocumentRepository documents,
        IFileStorageProvider fileStorage,
        IQueueProvider queue,
        global::PeonyAI.KnowledgeBase? additionalKnowledgeBase = null)
    {
        StubKnowledgeBaseRepository knowledgeBases = new(knowledgeBase);
        if (additionalKnowledgeBase is not null)
        {
            knowledgeBases.KnowledgeBases.Add(additionalKnowledgeBase);
        }

        return new KnowledgeBaseDocumentService(
            new StubPersistenceProvider(knowledgeBases, documents),
            fileStorage,
            queue);
    }

    private static global::PeonyAI.KnowledgeBase CreateKnowledgeBase(Guid ownerUserId) => new()
    {
        Id = Guid.CreateVersion7(),
        OwnerUserId = ownerUserId,
        Name = "Product knowledge",
        Description = string.Empty,
        CreatedTime = DateTimeOffset.UtcNow,
        UpdatedTime = DateTimeOffset.UtcNow,
    };

    private sealed class InMemoryKnowledgeBaseDocumentRepository : IKnowledgeBaseDocumentRepository
    {
        private readonly Dictionary<Guid, KnowledgeBaseDocument> _documents = [];

        public int Count => this._documents.Count;

        public Task<KnowledgeBaseDocument> AddDocument(KnowledgeBaseDocument document, CancellationToken ct = default)
        {
            ct.ThrowIfCancellationRequested();
            this._documents.Add(document.Id, document);
            return Task.FromResult(document);
        }

        public Task<KnowledgeBaseDocument> GetDocument(Guid documentId, CancellationToken ct = default)
        {
            ct.ThrowIfCancellationRequested();
            return Task.FromResult(this._documents.TryGetValue(documentId, out KnowledgeBaseDocument? document)
                ? document
                : throw new KeyNotFoundException());
        }

        public Task<IReadOnlyList<KnowledgeBaseDocument>> ListDocumentsByKnowledgeBase(
            Guid knowledgeBaseId,
            CancellationToken ct = default)
        {
            ct.ThrowIfCancellationRequested();
            IReadOnlyList<KnowledgeBaseDocument> result =
                [.. this._documents.Values.Where(document => document.KnowledgeBaseId == knowledgeBaseId)];
            return Task.FromResult(result);
        }

        public Task<bool> UpdateDocument(KnowledgeBaseDocument document, CancellationToken ct = default)
        {
            ct.ThrowIfCancellationRequested();
            this._documents[document.Id] = document;
            return Task.FromResult(true);
        }

        public Task<bool> DeleteDocument(Guid documentId, CancellationToken ct = default)
        {
            ct.ThrowIfCancellationRequested();
            return Task.FromResult(this._documents.Remove(documentId));
        }
    }

    private sealed class StubKnowledgeBaseRepository(global::PeonyAI.KnowledgeBase knowledgeBase) : IKnowledgeBaseRepository
    {
        public List<global::PeonyAI.KnowledgeBase> KnowledgeBases { get; } = [knowledgeBase];

        public Task<global::PeonyAI.KnowledgeBase> GetKnowledgeBase(Guid knowledgeBaseId, CancellationToken ct = default)
        {
            ct.ThrowIfCancellationRequested();
            return Task.FromResult(this.KnowledgeBases.SingleOrDefault(item => item.Id == knowledgeBaseId)
                ?? throw new KeyNotFoundException());
        }

        public Task<global::PeonyAI.KnowledgeBase> AddKnowledgeBase(global::PeonyAI.KnowledgeBase value, CancellationToken ct = default) => throw new NotSupportedException();

        public Task<global::PeonyAI.KnowledgeBase> UpdateKnowledgeBase(global::PeonyAI.KnowledgeBase value, CancellationToken ct = default) => throw new NotSupportedException();

        public Task<bool> DeleteKnowledgeBase(Guid id, CancellationToken ct = default) => throw new NotSupportedException();

        public Task<PagedResult<global::PeonyAI.KnowledgeBase>> ListKnowledgeBases(Pagination pagination, SortOrder sort, CancellationToken ct = default) => throw new NotSupportedException();
    }

    private sealed class StubPersistenceProvider(
        IKnowledgeBaseRepository knowledgeBases,
        IKnowledgeBaseDocumentRepository documents) : IPersistenceProvider
    {
        public TRepository GetRepository<TRepository>() where TRepository : notnull =>
            typeof(TRepository) == typeof(IKnowledgeBaseRepository)
                ? (TRepository)knowledgeBases
                : typeof(TRepository) == typeof(IKnowledgeBaseDocumentRepository)
                    ? (TRepository)documents
                    : throw new NotSupportedException();

        public Task ExecuteInTransactionAsync(Func<CancellationToken, Task> action, CancellationToken ct = default) => action(ct);

        public Task<TResult> ExecuteInTransactionAsync<TResult>(Func<CancellationToken, Task<TResult>> action, CancellationToken ct = default) => action(ct);

        public Task ExecuteInTransactionAsync(IsolationLevel isolationLevel, Func<CancellationToken, Task> action, CancellationToken ct = default) => action(ct);

        public Task<TResult> ExecuteInTransactionAsync<TResult>(IsolationLevel isolationLevel, Func<CancellationToken, Task<TResult>> action, CancellationToken ct = default) => action(ct);
    }

    private sealed class RecordingFileStorage : IFileStorageProvider
    {
        private readonly Dictionary<(string Container, string Key), byte[]> _files = [];

        public int UploadCount { get; private set; }

        public int StoredCount => this._files.Count;

        public bool Exists(string container, string key) => this._files.ContainsKey((container, key));

        public async Task<FileUploadResult> UploadAsync(string container, string key, Stream content, FileMetadata metadata, CancellationToken ct = default)
        {
            this.UploadCount++;
            await using MemoryStream buffer = new();
            await content.CopyToAsync(buffer, ct);
            this._files[(container, key)] = buffer.ToArray();
            return new FileUploadResult(container, key, buffer.Length, "etag", DateTimeOffset.UtcNow);
        }

        public Task<FileDownloadResponse> DownloadAsync(string container, string key, CancellationToken ct = default) => throw new NotSupportedException();

        public Task<bool> ExistsAsync(string container, string key, CancellationToken ct = default) => Task.FromResult(this.Exists(container, key));

        public Task DeleteAsync(string container, string key, CancellationToken ct = default)
        {
            this._files.Remove((container, key));
            return Task.CompletedTask;
        }

        public Task<Uri> CreatePresignedUploadUrlAsync(string container, string key, TimeSpan ttl, CancellationToken ct = default) => throw new NotSupportedException();

        public Task<Uri> CreatePresignedDownloadUrlAsync(string container, string key, TimeSpan ttl, CancellationToken ct = default) => throw new NotSupportedException();

        public async IAsyncEnumerable<FileObjectInfo> ListAsync(string container, string? prefix = null, [EnumeratorCancellation] CancellationToken ct = default)
        {
            await Task.CompletedTask;
            yield break;
        }
    }

    private sealed class RecordingQueue : IQueueProvider
    {
        public Exception? EnqueueException { get; init; }

        public int EnqueueCount { get; private set; }

        public KnowledgeBaseDocumentParseRequest? LastPayload { get; private set; }

        public Task EnqueueAsync<T>(string queueName, MessageEnvelope<T> message, CancellationToken ct = default)
        {
            this.EnqueueCount++;
            if (this.EnqueueException is not null)
            {
                throw this.EnqueueException;
            }

            this.LastPayload = message.Payload as KnowledgeBaseDocumentParseRequest;
            return Task.CompletedTask;
        }

        public async IAsyncEnumerable<MessageEnvelope<T>> DequeueAsync<T>(string queueName, [EnumeratorCancellation] CancellationToken ct = default)
        {
            await Task.CompletedTask;
            yield break;
        }

        public Task AcknowledgeAsync(string queueName, string messageId, CancellationToken ct = default) => Task.CompletedTask;

        public Task NegativeAcknowledgeAsync(string queueName, string messageId, CancellationToken ct = default) => Task.CompletedTask;
    }
}
