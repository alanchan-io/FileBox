using FileBox.Models;
using FileBox.Services;

namespace FileBox.Tests;

public sealed class ShellFileTransferIntegrationTests
{
    [Fact]
    public async Task IfileOperation_CopiesAndMovesUnicodePath()
    {
        using var directory = new TestDirectory();
        var source = directory.CreateFile("來源 空白 😀.txt", "IFileOperation");
        var firstDestination = directory.CreateDirectory("複製 目的地");
        var secondDestination = directory.CreateDirectory("移動 目的地");
        var operation = new ShellFileTransferOperation();

        await operation.ExecuteAsync(
            source,
            firstDestination,
            TransferMode.Copy,
            CancellationToken.None).WaitAsync(TimeSpan.FromSeconds(20));

        var copied = Path.Combine(firstDestination, Path.GetFileName(source));
        Assert.True(File.Exists(source));
        Assert.True(File.Exists(copied));
        Assert.Equal("IFileOperation", File.ReadAllText(copied));

        await operation.ExecuteAsync(
            copied,
            secondDestination,
            TransferMode.Move,
            CancellationToken.None).WaitAsync(TimeSpan.FromSeconds(20));

        var moved = Path.Combine(secondDestination, Path.GetFileName(source));
        Assert.False(File.Exists(copied));
        Assert.True(File.Exists(moved));
        Assert.Equal("IFileOperation", File.ReadAllText(moved));
    }

    [Fact]
    public async Task IfileOperation_CopiesAndMovesDirectoryTree()
    {
        using var directory = new TestDirectory();
        var sourceDirectory = directory.CreateDirectory("來源資料夾");
        _ = directory.CreateFile(
            "來源資料夾/子資料夾/內容 檔.txt",
            "directory-tree");
        var firstDestination = directory.CreateDirectory("資料夾目的地一");
        var secondDestination = directory.CreateDirectory("資料夾目的地二");
        var operation = new ShellFileTransferOperation();

        await operation.ExecuteAsync(
            sourceDirectory,
            firstDestination,
            TransferMode.Copy,
            CancellationToken.None).WaitAsync(TimeSpan.FromSeconds(20));

        var copiedDirectory = Path.Combine(
            firstDestination,
            Path.GetFileName(sourceDirectory));
        Assert.True(Directory.Exists(sourceDirectory));
        Assert.True(Directory.Exists(copiedDirectory));
        Assert.Equal(
            "directory-tree",
            File.ReadAllText(Path.Combine(
                copiedDirectory,
                "子資料夾",
                "內容 檔.txt")));

        await operation.ExecuteAsync(
            copiedDirectory,
            secondDestination,
            TransferMode.Move,
            CancellationToken.None).WaitAsync(TimeSpan.FromSeconds(20));

        var movedDirectory = Path.Combine(
            secondDestination,
            Path.GetFileName(sourceDirectory));
        Assert.False(Directory.Exists(copiedDirectory));
        Assert.True(Directory.Exists(movedDirectory));
        Assert.True(File.Exists(Path.Combine(movedDirectory, "子資料夾", "內容 檔.txt")));
    }

    [Fact]
    public void ShellIconService_ReturnsIconsForFileAndDirectory()
    {
        using var directory = new TestDirectory();
        var file = directory.CreateFile("圖示 測試 😀.txt");
        var folder = directory.CreateDirectory("資料夾 圖示");
        var service = new ShellItemIconService();

        var fileIcon = service.LoadIcon(file, isDirectory: false);
        var folderIcon = service.LoadIcon(folder, isDirectory: true);

        Assert.NotNull(fileIcon);
        Assert.True(fileIcon.IsFrozen);
        Assert.NotNull(folderIcon);
        Assert.True(folderIcon.IsFrozen);
    }
}
