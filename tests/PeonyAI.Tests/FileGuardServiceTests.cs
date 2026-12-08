// Copyright (c) ShuaiHua Du. All rights reserved.

using Microsoft.Data.Sqlite;
using PeonyAI.Abstractions.Agents;
using PeonyAI.Abstractions.Folders;
using PeonyAI.Storage;
using PeonyAI.Tools;

namespace PeonyAI.Tests;

[TestClass]
public sealed class FileGuardServiceTests
{
    private string _tempRoot = string.Empty;
    private string _folderRoot = string.Empty;
    private PeonySqliteStore _store = null!;
    private FileGuardService _fileGuard = null!;

    [TestInitialize]
    public async Task InitializeAsync()
    {
        this._tempRoot = Path.Combine(Path.GetTempPath(), $"peonyai-guard-{Guid.NewGuid():N}");
        this._folderRoot = Path.Combine(this._tempRoot, "work");
        Directory.CreateDirectory(this._folderRoot);
        this._store = new PeonySqliteStore(Path.Combine(this._tempRoot, "peonyai.db"));
        await this._store.InitializeAsync().ConfigureAwait(false);
        this._fileGuard = new FileGuardService(this._store, Path.Combine(this._tempRoot, "checkpoints"));
    }

    [TestCleanup]
    public void Cleanup()
    {
        if (Directory.Exists(this._tempRoot))
        {
            using SqliteConnection poolKey = new(new SqliteConnectionStringBuilder
            {
                DataSource = Path.Combine(this._tempRoot, "peonyai.db"),
                Mode = SqliteOpenMode.ReadWriteCreate,
            }.ToString());
            SqliteConnection.ClearPool(poolKey);
            Directory.Delete(this._tempRoot, recursive: true);
        }
    }

    [TestMethod]
    public void ResolveSafePath_RejectsPathTraversal()
    {
        // Arrange & Act & Assert
        Assert.ThrowsExactly<UnauthorizedAccessException>(() =>
            FileGuardService.ResolveSafePath(this._folderRoot, Path.Combine("..", "outside.txt")));
    }

    [TestMethod]
    public async Task WriteDeleteAndRestore_RestoresOriginalFilesAndRemovesCreatedFilesAsync()
    {
        // Arrange
        FolderInfo folder = await this._store.UpsertFolderAsync(this._folderRoot, "Work").ConfigureAwait(false);
        TaskRecord task = await this._store.CreateTaskAsync(folder.Id, "整理文档", "peony", ExecutionMode.AutoHandle).ConfigureAwait(false);
        string existingPath = Path.Combine(this._folderRoot, "report.md");
        await File.WriteAllTextAsync(existingPath, "original-content").ConfigureAwait(false);

        // Act
        await this._fileGuard.WriteTextFileAsync(task.Id, this._folderRoot, "report.md", "updated-content").ConfigureAwait(false);
        await this._fileGuard.WriteTextFileAsync(task.Id, this._folderRoot, "new-note.md", "created-content").ConfigureAwait(false);
        int restored = await this._fileGuard.RestoreAsync(task.Id, this._folderRoot).ConfigureAwait(false);
        IReadOnlyList<FileChangeRecord> changes = await this._store.ListFileChangesAsync(task.Id).ConfigureAwait(false);

        // Assert
        Assert.AreEqual(2, restored);
        Assert.AreEqual("original-content", await File.ReadAllTextAsync(existingPath).ConfigureAwait(false));
        Assert.IsFalse(File.Exists(Path.Combine(this._folderRoot, "new-note.md")));
        Assert.IsTrue(changes.All(static c => c.Restored));
    }
}
