// Copyright (c) ShuaiHua Du. All rights reserved.

namespace PeonyAI.Tests;

[TestClass]
public sealed class FileGuardServiceTests
{
    private string _tempRoot = string.Empty;
    private string _folderRoot = string.Empty;

    [TestInitialize]
    public void Initialize()
    {
        this._tempRoot = Path.Combine(Path.GetTempPath(), $"peonyai-guard-{Guid.NewGuid():N}");
        this._folderRoot = Path.Combine(this._tempRoot, "work");
        Directory.CreateDirectory(this._folderRoot);
    }

    [TestCleanup]
    public void Cleanup()
    {
        if (Directory.Exists(this._tempRoot))
        {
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
}
