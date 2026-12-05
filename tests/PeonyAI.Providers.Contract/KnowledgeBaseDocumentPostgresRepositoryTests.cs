// Copyright (c) ShuaiHua Du. All rights reserved.

using PeonyAI.Persistence;
using PeonyAI.Persistence.EFCore;
using PeonyAI.Persistence.EFCore.Postgres.DependencyInjection;
using Microsoft.EntityFrameworkCore;
using Testcontainers.PostgreSql;

namespace PeonyAI.Providers.Contract;

/// <summary>
/// 验证 PostgreSQL 知识库文档 Repository 的持久化契约。
/// </summary>
[TestClass]
[DoNotParallelize]
public sealed class KnowledgeBaseDocumentPostgresRepositoryTests
{
    private static PostgreSqlContainer? container;

    /// <summary>
    /// 启动真实 PostgreSQL 测试容器。
    /// </summary>
    /// <param name="_">MSTest 测试上下文。</param>
    /// <returns>表示异步初始化操作的任务。</returns>
    [ClassInitialize]
    public static async Task ClassInitializeAsync(TestContext _)
    {
        container = new PostgreSqlBuilder(ContainerImageConfiguration.GetRequired("Tests:Postgres")).Build();
        await container.StartAsync();
        await using ServiceProvider provider = BuildServiceProvider();
        PeonyAIDbContext db = provider.GetRequiredService<PeonyAIDbContext>();
        await db.Database.EnsureCreatedAsync();
    }

    /// <summary>
    /// 释放 PostgreSQL 测试容器。
    /// </summary>
    /// <returns>表示异步清理操作的任务。</returns>
    [ClassCleanup]
    public static async Task ClassCleanupAsync()
    {
        if (container is not null)
        {
            await container.DisposeAsync();
        }
    }

    /// <summary>
    /// 验证同一作用域内可连续更新文档处理状态。
    /// </summary>
    [TestMethod]
    public async Task UpdateDocument_TwiceInSameScope_PersistsLatestStateAsync()
    {
        // Arrange
        await ResetDatabaseAsync();
        Guid ownerUserId = Guid.CreateVersion7();
        Guid knowledgeBaseId = Guid.CreateVersion7();
        Guid documentId = Guid.CreateVersion7();
        DateTimeOffset createdTime = new(2026, 9, 29, 0, 0, 0, TimeSpan.Zero);
        KnowledgeBase knowledgeBase = new()
        {
            Id = knowledgeBaseId,
            OwnerUserId = ownerUserId,
            Name = "Repository contract",
            Description = "Knowledge base document update verification.",
            CreatedTime = createdTime,
            UpdatedTime = createdTime,
        };
        KnowledgeBaseDocument document = new()
        {
            Id = documentId,
            KnowledgeBaseId = knowledgeBaseId,
            OwnerUserId = ownerUserId,
            FileName = "contract.txt",
            ContentType = "text/plain",
            SizeBytes = 8,
            StorageContainer = "knowledge-base",
            StorageKey = "contract/original.txt",
            ParseStatus = KnowledgeBaseDocumentParseStatus.Pending,
            CreatedTime = createdTime,
            UpdatedTime = createdTime,
        };
        await using (ServiceProvider arrangeProvider = BuildServiceProvider())
        {
            IUserRepository users = arrangeProvider.GetRequiredService<IUserRepository>();
            IKnowledgeBaseRepository knowledgeBases = arrangeProvider.GetRequiredService<IKnowledgeBaseRepository>();
            IKnowledgeBaseDocumentRepository documents = arrangeProvider.GetRequiredService<IKnowledgeBaseDocumentRepository>();
            _ = await users.AddUser(new User
            {
                Id = ownerUserId,
                Username = $"owner-{ownerUserId:N}"[..20],
                PasswordHash = "hash",
                CreatedTime = createdTime,
                UpdatedTime = createdTime,
            });
            _ = await knowledgeBases.AddKnowledgeBase(knowledgeBase);
            _ = await documents.AddDocument(document);
        }

        await using ServiceProvider actProvider = BuildServiceProvider();
        IKnowledgeBaseDocumentRepository repository = actProvider.GetRequiredService<IKnowledgeBaseDocumentRepository>();
        KnowledgeBaseDocument loaded = await repository.GetDocument(documentId);

        // Act
        bool processingUpdated = await repository.UpdateDocument(loaded with
        {
            ParseStatus = KnowledgeBaseDocumentParseStatus.Processing,
            UpdatedTime = createdTime.AddMinutes(1),
        });
        bool succeededUpdated = await repository.UpdateDocument(loaded with
        {
            ExtractedTextStorageKey = "contract/original.txt.txt",
            ParseStatus = KnowledgeBaseDocumentParseStatus.Succeeded,
            UpdatedTime = createdTime.AddMinutes(2),
        });
        KnowledgeBaseDocument persisted = await repository.GetDocument(documentId);

        // Assert
        Assert.IsTrue(processingUpdated);
        Assert.IsTrue(succeededUpdated);
        Assert.AreEqual(KnowledgeBaseDocumentParseStatus.Succeeded, persisted.ParseStatus);
        Assert.AreEqual("contract/original.txt.txt", persisted.ExtractedTextStorageKey);
    }

    private static async Task ResetDatabaseAsync()
    {
        await using ServiceProvider provider = BuildServiceProvider();
        PeonyAIDbContext db = provider.GetRequiredService<PeonyAIDbContext>();
        _ = await db.Database.ExecuteSqlRawAsync(
            "TRUNCATE TABLE knowledge_base_documents, knowledge_bases, users CASCADE;");
    }

    private static ServiceProvider BuildServiceProvider()
    {
        ServiceCollection services = new();
        services.AddLogging();
        IPeonyAIBuilder builder = services.AddPeonyAI(new ConfigurationBuilder().Build());
        builder.UsePostgres(container!.GetConnectionString());
        return services.BuildServiceProvider();
    }
}
