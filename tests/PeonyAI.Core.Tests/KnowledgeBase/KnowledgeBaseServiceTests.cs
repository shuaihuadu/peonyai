// Copyright (c) ShuaiHua Du. All rights reserved.

namespace PeonyAI.Core.Tests.KnowledgeBase;

/// <summary>
/// 验证独立知识库的创建、浏览和管理权限。
/// </summary>
[TestClass]
public sealed class KnowledgeBaseServiceTests
{
    /// <summary>
    /// 验证创建知识库时会规范化名称和描述并记录所有者。
    /// </summary>
    [TestMethod]
    public async Task CreateKnowledgeBaseAsync_WithValidRequest_PersistsNormalizedKnowledgeBaseAsync()
    {
        // Arrange
        Guid ownerUserId = Guid.CreateVersion7();
        InMemoryKnowledgeBaseRepository repository = new();
        KnowledgeBaseService service = CreateService(repository);
        KnowledgeBaseCreateRequest request = new()
        {
            Name = "  产品与服务手册  ",
            Description = "  客服与售前共用资料。  ",
        };

        // Act
        global::PeonyAI.KnowledgeBase result = await service.CreateKnowledgeBaseAsync(request, ownerUserId);

        // Assert
        Assert.AreEqual(ownerUserId, result.OwnerUserId);
        Assert.AreEqual("产品与服务手册", result.Name);
        Assert.AreEqual("客服与售前共用资料。", result.Description);
        Assert.AreEqual(1, repository.Count);
    }

    /// <summary>
    /// 验证知识库列表包含其他用户创建的可引用资源。
    /// </summary>
    [TestMethod]
    public async Task ListKnowledgeBasesAsync_WithMultipleOwners_ReturnsAllKnowledgeBasesAsync()
    {
        // Arrange
        InMemoryKnowledgeBaseRepository repository = new();
        KnowledgeBaseService service = CreateService(repository);
        await service.CreateKnowledgeBaseAsync(CreateRequest("产品手册"), Guid.CreateVersion7());
        await service.CreateKnowledgeBaseAsync(CreateRequest("合同资料"), Guid.CreateVersion7());

        // Act
        IReadOnlyList<global::PeonyAI.KnowledgeBase> result = await service.ListKnowledgeBasesAsync();

        // Assert
        Assert.AreEqual(2, result.Count);
    }

    /// <summary>
    /// 验证非所有者且非管理员不能修改知识库。
    /// </summary>
    [TestMethod]
    public async Task UpdateKnowledgeBaseAsync_ByRegularNonOwner_ThrowsAsync()
    {
        // Arrange
        Guid ownerUserId = Guid.CreateVersion7();
        InMemoryKnowledgeBaseRepository repository = new();
        KnowledgeBaseService service = CreateService(repository);
        global::PeonyAI.KnowledgeBase knowledgeBase = await service.CreateKnowledgeBaseAsync(
            CreateRequest("产品手册"),
            ownerUserId);
        KnowledgeBaseUpdateRequest request = new() { Name = "新名称", Description = string.Empty };

        // Act
        Task ActAsync() => service.UpdateKnowledgeBaseAsync(
            knowledgeBase.Id,
            request,
            Guid.CreateVersion7(),
            actorIsAdmin: false);

        // Assert
        await Assert.ThrowsExactlyAsync<UnauthorizedAccessException>(ActAsync);
    }

    /// <summary>
    /// 验证管理员可以维护其他用户创建的知识库。
    /// </summary>
    [TestMethod]
    public async Task UpdateKnowledgeBaseAsync_ByAdmin_UpdatesKnowledgeBaseAsync()
    {
        // Arrange
        InMemoryKnowledgeBaseRepository repository = new();
        KnowledgeBaseService service = CreateService(repository);
        global::PeonyAI.KnowledgeBase knowledgeBase = await service.CreateKnowledgeBaseAsync(
            CreateRequest("产品手册"),
            Guid.CreateVersion7());
        KnowledgeBaseUpdateRequest request = new() { Name = "产品与服务手册", Description = "共享资料" };

        // Act
        global::PeonyAI.KnowledgeBase result = await service.UpdateKnowledgeBaseAsync(
            knowledgeBase.Id,
            request,
            Guid.CreateVersion7(),
            actorIsAdmin: true);

        // Assert
        Assert.AreEqual("产品与服务手册", result.Name);
        Assert.AreEqual("共享资料", result.Description);
    }

    private static KnowledgeBaseCreateRequest CreateRequest(string name) => new()
    {
        Name = name,
        Description = string.Empty,
    };

    private static KnowledgeBaseService CreateService(IKnowledgeBaseRepository repository) =>
        new(new StubPersistenceProvider(repository));

    private sealed class InMemoryKnowledgeBaseRepository : IKnowledgeBaseRepository
    {
        private readonly Dictionary<Guid, global::PeonyAI.KnowledgeBase> _knowledgeBases = [];

        public int Count => this._knowledgeBases.Count;

        public Task<global::PeonyAI.KnowledgeBase> AddKnowledgeBase(
            global::PeonyAI.KnowledgeBase knowledgeBase,
            CancellationToken ct = default)
        {
            ct.ThrowIfCancellationRequested();
            this._knowledgeBases.Add(knowledgeBase.Id, knowledgeBase);
            return Task.FromResult(knowledgeBase);
        }

        public Task<global::PeonyAI.KnowledgeBase> UpdateKnowledgeBase(
            global::PeonyAI.KnowledgeBase knowledgeBase,
            CancellationToken ct = default)
        {
            ct.ThrowIfCancellationRequested();
            this._knowledgeBases[knowledgeBase.Id] = knowledgeBase;
            return Task.FromResult(knowledgeBase);
        }

        public Task<global::PeonyAI.KnowledgeBase> GetKnowledgeBase(
            Guid knowledgeBaseId,
            CancellationToken ct = default)
        {
            ct.ThrowIfCancellationRequested();
            return Task.FromResult(this._knowledgeBases.TryGetValue(
                knowledgeBaseId,
                out global::PeonyAI.KnowledgeBase? knowledgeBase)
                    ? knowledgeBase
                    : throw new KeyNotFoundException());
        }

        public Task<bool> DeleteKnowledgeBase(Guid knowledgeBaseId, CancellationToken ct = default)
        {
            ct.ThrowIfCancellationRequested();
            return Task.FromResult(this._knowledgeBases.Remove(knowledgeBaseId));
        }

        public Task<PagedResult<global::PeonyAI.KnowledgeBase>> ListKnowledgeBases(
            Pagination pagination,
            SortOrder sort,
            CancellationToken ct = default)
        {
            ct.ThrowIfCancellationRequested();
            List<global::PeonyAI.KnowledgeBase> all = [.. this._knowledgeBases.Values
                .OrderByDescending(knowledgeBase => knowledgeBase.UpdatedTime)];
            List<global::PeonyAI.KnowledgeBase> page = [.. all
                .Skip((pagination.Page - 1) * pagination.PageSize)
                .Take(pagination.PageSize)];
            return Task.FromResult(new PagedResult<global::PeonyAI.KnowledgeBase>(page, all.Count, pagination));
        }
    }

    private sealed class StubPersistenceProvider(IKnowledgeBaseRepository repository) : IPersistenceProvider
    {
        public TRepository GetRepository<TRepository>() where TRepository : notnull =>
            typeof(TRepository) == typeof(IKnowledgeBaseRepository)
                ? (TRepository)repository
                : throw new NotSupportedException();

        public Task ExecuteInTransactionAsync(
            Func<CancellationToken, Task> action,
            CancellationToken ct = default) => action(ct);

        public Task<TResult> ExecuteInTransactionAsync<TResult>(
            Func<CancellationToken, Task<TResult>> action,
            CancellationToken ct = default) => action(ct);

        public Task ExecuteInTransactionAsync(
            IsolationLevel isolationLevel,
            Func<CancellationToken, Task> action,
            CancellationToken ct = default) => action(ct);

        public Task<TResult> ExecuteInTransactionAsync<TResult>(
            IsolationLevel isolationLevel,
            Func<CancellationToken, Task<TResult>> action,
            CancellationToken ct = default) => action(ct);
    }
}
