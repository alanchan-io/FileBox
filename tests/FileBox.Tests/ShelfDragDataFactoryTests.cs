using System.Windows;
using FileBox.Models;
using FileBox.Services;

namespace FileBox.Tests;

public sealed class ShelfDragDataFactoryTests
{
    [Theory]
    [InlineData(TransferMode.Copy, 1)]
    [InlineData(TransferMode.Move, 2)]
    public void Create_ProvidesFileDropAndPreferredEffect(
        TransferMode mode,
        int expectedEffect)
    {
        string[] paths =
        [
            @"C:\暫存\檔案 空白.txt",
            @"C:\暫存\資料夾 😀"
        ];

        var data = ShelfDragDataFactory.Create(paths, mode);

        var fileDrop = Assert.IsType<string[]>(
            data.GetData(System.Windows.DataFormats.FileDrop));
        Assert.Equal(paths, fileDrop);

        var stream = Assert.IsAssignableFrom<Stream>(
            data.GetData(ShelfDragDataFactory.PreferredDropEffectFormat));
        using var reader = new BinaryReader(
            stream,
            System.Text.Encoding.UTF8,
            leaveOpen: true);
        Assert.Equal(expectedEffect, reader.ReadInt32());
    }

    [Fact]
    public void Create_RejectsEmptyPathList()
    {
        Assert.Throws<ArgumentException>(
            () => ShelfDragDataFactory.Create([], TransferMode.Copy));
    }
}
