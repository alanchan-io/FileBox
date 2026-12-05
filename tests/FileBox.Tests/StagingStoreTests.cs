using FileBox.Services;

namespace FileBox.Tests;

public sealed class StagingStoreTests
{
    [Fact]
    public void AddPaths_DeduplicatesCaseInsensitivelyAndContinuesBatch()
    {
        using var directory = new TestDirectory();
        var first = directory.CreateFile("報告.txt");
        var second = directory.CreateFile("第二個.txt");
        var store = new StagingStore();

        var firstResult = store.AddPaths([first, first.ToUpperInvariant()]);
        var secondResult = store.AddPaths([second, Path.Combine(directory.Path, "不存在.txt")]);

        Assert.Equal(1, firstResult.AddedCount);
        Assert.Equal(1, firstResult.DuplicateCount);
        Assert.Equal(1, secondResult.AddedCount);
        Assert.Equal(1, secondResult.InvalidCount);
        Assert.Equal(2, store.Count);
    }

    [Fact]
    public void AddPaths_EnforcesMaximumOfFiftyItems()
    {
        using var directory = new TestDirectory();
        var paths = Enumerable.Range(0, 55)
            .Select(index => directory.CreateFile($"項目-{index:00}.txt"))
            .ToArray();
        var store = new StagingStore();

        var result = store.AddPaths(paths);

        Assert.Equal(50, result.AddedCount);
        Assert.Equal(5, result.CapacityRejectedCount);
        Assert.Equal(50, store.Count);
    }

    [Fact]
    public void AddPaths_StoresDirectoryWithoutReadingContents()
    {
        using var directory = new TestDirectory();
        var child = directory.CreateDirectory("資料夾");
        var file = directory.CreateFile("資料夾/內部.txt", "內容");
        var store = new StagingStore();

        var fileContentBefore = File.ReadAllText(file);
        var lastWriteBefore = File.GetLastWriteTimeUtc(file);

        var result = store.AddPaths([child]);

        var item = Assert.Single(store.Items);
        Assert.Equal(1, result.AddedCount);
        Assert.True(item.IsDirectory);
        Assert.Null(item.Size);
        Assert.True(File.Exists(file));
        Assert.Equal(fileContentBefore, File.ReadAllText(file));
        Assert.Equal(lastWriteBefore, File.GetLastWriteTimeUtc(file));
    }

    [Fact]
    public void RemoveAndClear_RaiseChangedOnlyWhenStateChanges()
    {
        using var directory = new TestDirectory();
        var path = directory.CreateFile("檔案.txt");
        var store = new StagingStore();
        var changeCount = 0;
        store.Changed += (_, _) => changeCount++;

        _ = store.AddPaths([path]);
        Assert.True(store.Remove(path));
        Assert.False(store.Remove(path));
        _ = store.AddPaths([path]);
        store.Clear();
        store.Clear();

        Assert.Equal(4, changeCount);
        Assert.Equal(0, store.Count);
    }

    [Fact]
    public void UpdateMissingStates_MarksDeletedSourceWithoutRemovingIt()
    {
        using var directory = new TestDirectory();
        var path = directory.CreateFile("稍後刪除.txt");
        var store = new StagingStore();
        _ = store.AddPaths([path]);

        File.Delete(path);
        store.UpdateMissingStates();

        var item = Assert.Single(store.Items);
        Assert.True(item.IsMissing);
    }

    [Fact]
    public void AddPaths_RejectsBlankAndMalformedPaths()
    {
        var store = new StagingStore();

        var result = store.AddPaths(["", "   ", "bad\0path"]);

        Assert.Equal(3, result.InvalidCount);
        Assert.Empty(store.Items);
    }

    [Fact]
    public async Task AsyncPathChecks_UpdateStoreWithoutCallingThreadIo()
    {
        using var directory = new TestDirectory();
        var path = directory.CreateFile("背景檢查.txt");
        var store = new StagingStore();

        var addResult = await store.AddPathsAsync([path]);
        File.Delete(path);
        await store.UpdateMissingStatesAsync();

        Assert.Equal(1, addResult.AddedCount);
        Assert.True(Assert.Single(store.Items).IsMissing);
    }
}
