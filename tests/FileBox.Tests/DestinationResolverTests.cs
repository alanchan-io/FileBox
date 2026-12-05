using FileBox.Models;
using FileBox.Services;
using FileBox.Interop;

namespace FileBox.Tests;

public sealed class DestinationResolverTests
{
    [Fact]
    public void CaptureBeforeShelf_UsesActualForegroundExplorer()
    {
        using var directory = new TestDirectory();
        var windowA = directory.CreateDirectory("A");
        var windowB = directory.CreateDirectory("B");
        var selection = new FakeExplorerSelectionService
        {
            LastExplorerContext = new ExplorerContext(
                new nint(1),
                windowA,
                []),
            ForegroundContext = new ExplorerContext(
                new nint(2),
                windowB,
                []),
        };
        var pickerCalls = 0;
        var resolver = new DestinationResolver(selection, _ =>
        {
            pickerCalls++;
            return windowA;
        });

        var captured = resolver.CaptureForegroundBeforeShelf();
        var destination = resolver.ResolveDestination();

        Assert.Equal(windowB, captured);
        Assert.Equal(windowB, destination);
        Assert.Equal(0, pickerCalls);
    }

    [Fact]
    public void NoForegroundExplorer_OpensPickerInsteadOfUsingOldContext()
    {
        using var directory = new TestDirectory();
        var staleFolder = directory.CreateDirectory("舊視窗");
        var pickedFolder = directory.CreateDirectory("選擇器");
        var selection = new FakeExplorerSelectionService
        {
            LastExplorerContext = new ExplorerContext(
                new nint(1),
                staleFolder,
                []),
            ForegroundContext = null,
        };
        var resolver = new DestinationResolver(selection, _ => pickedFolder);

        Assert.Null(resolver.CaptureForegroundBeforeShelf());
        var destination = resolver.ResolveDestination();

        Assert.Equal(pickedFolder, destination);
        Assert.Equal(2, selection.ForegroundReadCount);
    }

    [Fact]
    public void CaptureA_ThenForegroundB_ResolvesToB()
    {
        using var directory = new TestDirectory();
        var folderA = directory.CreateDirectory("A");
        var folderB = directory.CreateDirectory("B");
        var selection = new FakeExplorerSelectionService
        {
            ForegroundContext = new ExplorerContext(new nint(1), folderA, [])
        };
        var pickerCalls = 0;
        var resolver = new DestinationResolver(selection, _ =>
        {
            pickerCalls++;
            return null;
        });
        Assert.Equal(folderA, resolver.CaptureForegroundBeforeShelf());

        selection.ForegroundContext =
            new ExplorerContext(new nint(2), folderB, []);
        var destination = resolver.ResolveDestination();

        Assert.Equal(folderB, destination);
        Assert.Equal(0, pickerCalls);
    }

    [Fact]
    public void ActivationClear_AfterCaptureA_WithoutCurrentExplorer_UsesPicker()
    {
        using var directory = new TestDirectory();
        var folderA = directory.CreateDirectory("A");
        var picked = directory.CreateDirectory("Picker");
        var selection = new FakeExplorerSelectionService
        {
            ForegroundContext = new ExplorerContext(new nint(1), folderA, [])
        };
        var resolver = new DestinationResolver(selection, _ => picked);
        _ = resolver.CaptureForegroundBeforeShelf();
        resolver.ClearActivationCapture();
        selection.ForegroundContext = null;

        var destination = resolver.ResolveDestination();

        Assert.Equal(picked, destination);
    }

    [Fact]
    public void InvalidPreferredManualFolder_DoesNotFallBackToExplorer()
    {
        using var directory = new TestDirectory();
        var picked = directory.CreateDirectory("替代");
        var selection = new FakeExplorerSelectionService
        {
            ForegroundContext = new ExplorerContext(
                new nint(2),
                directory.Path,
                [])
        };
        var resolver = new DestinationResolver(selection, _ => picked);

        var destination = resolver.ResolveDestination(
            Path.Combine(directory.Path, "已刪除"));

        Assert.Equal(picked, destination);
    }

    [Fact]
    public void ShellApplication_RejectsZeroWindowInsteadOfUsingFirstWindow()
    {
        var shell = new ShellApplication();

        Assert.Null(shell.GetExplorerContext(nint.Zero, readSelection: false));
    }

    private sealed class FakeExplorerSelectionService :
        IExplorerSelectionService
    {
        public ExplorerContext? LastExplorerContext { get; set; }

        public ExplorerContext? ForegroundContext { get; set; }

        public int ForegroundReadCount { get; private set; }

        public ExplorerContext? ReadForegroundSelection()
        {
            ForegroundReadCount++;
            return ForegroundContext;
        }

    }
}
