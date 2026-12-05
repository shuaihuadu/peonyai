// Copyright (c) ShuaiHua Du. All rights reserved.

using System.Security.Claims;
using PeonyAI.WebApi.Controllers;
using PeonyAI.WebApi.KnowledgeBase;

namespace PeonyAI.WebApi.Tests.Controllers;

/// <summary>
/// 验证知识库文档 API 的 multipart 适配和认证上下文传递。
/// </summary>
[TestClass]
public sealed class KnowledgeBaseDocumentsControllerTests
{
    /// <summary>
    /// 验证上传 API 把知识库、当前用户和文件元数据传入业务服务。
    /// </summary>
    [TestMethod]
    public async Task UploadAsync_WithAuthenticatedUser_ForwardsFileAsync()
    {
        // Arrange
        Guid knowledgeBaseId = Guid.CreateVersion7();
        Guid userId = Guid.CreateVersion7();
        RecordingKnowledgeBaseDocumentService service = new();
        KnowledgeBaseDocumentsController controller = CreateController(service, userId);
        byte[] bytes = "# Guide"u8.ToArray();
        FormFile file = new(new MemoryStream(bytes), 0, bytes.Length, "file", "guide.md")
        {
            Headers = new HeaderDictionary(),
            ContentType = "text/markdown",
        };

        // Act
        ActionResult<KnowledgeBaseDocumentResponse> result = await controller.UploadAsync(knowledgeBaseId, file, CancellationToken.None);
        CreatedResult created = (CreatedResult)result.Result!;
        KnowledgeBaseDocumentResponse response = (KnowledgeBaseDocumentResponse)created.Value!;

        // Assert
        Assert.AreEqual(StatusCodes.Status201Created, created.StatusCode);
        Assert.AreEqual(knowledgeBaseId, service.KnowledgeBaseId);
        Assert.AreEqual(userId, service.UserId);
        Assert.AreEqual("guide.md", service.FileName);
        Assert.AreEqual("text/markdown", service.ContentType);
        Assert.AreEqual(bytes.Length, service.SizeBytes);
        Assert.AreEqual(KnowledgeBaseDocumentParseStatus.Pending, response.ParseStatus);
    }

    private static KnowledgeBaseDocumentsController CreateController(
        IKnowledgeBaseDocumentService service,
        Guid userId)
    {
        ClaimsIdentity identity = new(
            [
                new Claim(ClaimTypes.NameIdentifier, userId.ToString()),
                new Claim(SessionClaimTypes.IsAdmin, bool.FalseString),
            ],
            "Test");
        return new KnowledgeBaseDocumentsController(service)
        {
            ControllerContext = new ControllerContext
            {
                HttpContext = new DefaultHttpContext { User = new ClaimsPrincipal(identity) },
            },
        };
    }

    private sealed class RecordingKnowledgeBaseDocumentService : IKnowledgeBaseDocumentService
    {
        public Guid KnowledgeBaseId { get; private set; }
        public Guid UserId { get; private set; }
        public string? FileName { get; private set; }
        public string? ContentType { get; private set; }
        public long SizeBytes { get; private set; }

        public Task<KnowledgeBaseDocument> UploadDocumentAsync(
            Guid knowledgeBaseId,
            Guid actorUserId,
            bool actorIsAdmin,
            string fileName,
            string contentType,
            long sizeBytes,
            Stream content,
            CancellationToken ct = default)
        {
            this.KnowledgeBaseId = knowledgeBaseId;
            this.UserId = actorUserId;
            this.FileName = fileName;
            this.ContentType = contentType;
            this.SizeBytes = sizeBytes;
            DateTimeOffset now = DateTimeOffset.UtcNow;
            return Task.FromResult(new KnowledgeBaseDocument
            {
                Id = Guid.CreateVersion7(),
                KnowledgeBaseId = knowledgeBaseId,
                OwnerUserId = actorUserId,
                FileName = fileName,
                ContentType = contentType,
                SizeBytes = sizeBytes,
                StorageContainer = "knowledge-base",
                StorageKey = "test/original.md",
                ParseStatus = KnowledgeBaseDocumentParseStatus.Pending,
                CreatedTime = now,
                UpdatedTime = now,
            });
        }

        public Task<IReadOnlyList<KnowledgeBaseDocument>> ListDocumentsAsync(Guid knowledgeBaseId, CancellationToken ct = default) => throw new NotSupportedException();

        public Task<bool> DeleteDocumentAsync(Guid knowledgeBaseId, Guid documentId, Guid actorUserId, bool actorIsAdmin, CancellationToken ct = default) => throw new NotSupportedException();
    }
}
