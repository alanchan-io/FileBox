using FileBox.Models;
using FileBox.Services;
using FileBox.ViewModels;

namespace FileBox.Tests;

public sealed class ShelfDestinationStateTests
{
    [Fact]
    public async Task ManualOnce_Success_ReturnsToAutoAndNextSendUsesCurrentFolder()
    {
        using var directory = new TestDirectory();
        var manualFolder = directory.CreateDirectory("B");
        var autoFolder = directory.CreateDirectory("C");
        using var fixture = CreateFixture(
            directory,
            manualFolder,
            autoFolder);
        var viewModel = fixture.ViewModel;

        Assert.Equal(
            DestinationSelectionState.Auto,
            viewModel.DestinationState);
        Assert.Equal(
            "送到：自動偵測目前資料夾",
            viewModel.DestinationText);
        Assert.False(viewModel.CanLockDestination);

        viewModel.ChooseDestinationCommand.Execute(null);

        Assert.Equal(
            DestinationSelectionState.ManualOnce,
            viewModel.DestinationState);
        Assert.Equal($"送到：本次：{manualFolder}", viewModel.DestinationText);

        await viewModel.SendAsync();

        Assert.Equal(
            DestinationSelectionState.Auto,
            viewModel.DestinationState);
        Assert.Equal(
            "送到：自動偵測目前資料夾",
            viewModel.DestinationText);
        Assert.Equal(manualFolder, Assert.Single(fixture.Transfer.Destinations));
        Assert.Equal(0, fixture.Resolver.ResolveCallCount);

        await viewModel.SendAsync();

        Assert.Equal(
            [manualFolder, autoFolder],
            fixture.Transfer.Destinations);
        Assert.Equal(1, fixture.Resolver.ResolveCallCount);
    }

    [Fact]
    public async Task Locked_SurvivesSuccess_UntilFollowCurrentFolderIsSelected()
    {
        using var directory = new TestDirectory();
        var manualFolder = directory.CreateDirectory("B");
        var autoFolder = directory.CreateDirectory("C");
        using var fixture = CreateFixture(
            directory,
            manualFolder,
            autoFolder);
        var viewModel = fixture.ViewModel;

        viewModel.ChooseDestinationCommand.Execute(null);
        Assert.True(viewModel.CanLockDestination);
        viewModel.IsDestinationLocked = true;

        Assert.Equal(
            DestinationSelectionState.Locked,
            viewModel.DestinationState);
        Assert.Equal($"送到：已鎖定：{manualFolder}", viewModel.DestinationText);

        await viewModel.SendAsync();
        await viewModel.SendAsync();

        Assert.Equal(
            DestinationSelectionState.Locked,
            viewModel.DestinationState);
        Assert.Equal(
            [manualFolder, manualFolder],
            fixture.Transfer.Destinations);

        viewModel.FollowCurrentDestinationCommand.Execute(null);

        Assert.Equal(
            DestinationSelectionState.Auto,
            viewModel.DestinationState);
        await viewModel.SendAsync();
        Assert.Equal(autoFolder, fixture.Transfer.Destinations[^1]);
    }

    [Fact]
    public async Task ManualOnce_AllItemsFail_RemainsAvailableForRetry()
    {
        using var directory = new TestDirectory();
        var manualFolder = directory.CreateDirectory("B");
        var autoFolder = directory.CreateDirectory("C");
        using var fixture = CreateFixture(
            directory,
            manualFolder,
            autoFolder);
        fixture.Transfer.Outcome = TransferOutcome.Failure;
        var viewModel = fixture.ViewModel;

        viewModel.ChooseDestinationCommand.Execute(null);
        await viewModel.SendAsync();

        Assert.Equal(
            DestinationSelectionState.ManualOnce,
            viewModel.DestinationState);
        Assert.Equal($"送到：本次：{manualFolder}", viewModel.DestinationText);
        Assert.Contains("失敗", viewModel.StatusText);
        Assert.Equal(0, fixture.Resolver.ResolveCallCount);
    }

    [Fact]
    public async Task ManualOnce_CanceledTransfer_RemainsAvailableForRetry()
    {
        using var directory = new TestDirectory();
        var manualFolder = directory.CreateDirectory("B");
        var autoFolder = directory.CreateDirectory("C");
        using var fixture = CreateFixture(
            directory,
            manualFolder,
            autoFolder);
        fixture.Transfer.Outcome = TransferOutcome.Canceled;
        var viewModel = fixture.ViewModel;

        viewModel.ChooseDestinationCommand.Execute(null);
        await viewModel.SendAsync();

        Assert.Equal(
            DestinationSelectionState.ManualOnce,
            viewModel.DestinationState);
        Assert.Equal($"送到：本次：{manualFolder}", viewModel.DestinationText);
        Assert.Contains("取消", viewModel.StatusText);
    }

    [Fact]
    public async Task ManualOnce_CanceledAfterPartialSuccess_RemainsForRetry()
    {
        using var directory = new TestDirectory();
        var manualFolder = directory.CreateDirectory("B");
        var autoFolder = directory.CreateDirectory("C");
        using var fixture = CreateFixture(
            directory,
            manualFolder,
            autoFolder);
        fixture.Transfer.Outcome =
            TransferOutcome.CanceledAfterPartialSuccess;
        var viewModel = fixture.ViewModel;

        viewModel.ChooseDestinationCommand.Execute(null);
        await viewModel.SendAsync();

        Assert.Equal(
            DestinationSelectionState.ManualOnce,
            viewModel.DestinationState);
        Assert.Equal($"送到：本次：{manualFolder}", viewModel.DestinationText);
        Assert.Contains("取消", viewModel.StatusText);
        Assert.True(viewModel.CanOpenDestination);
    }

    [Fact]
    public async Task ManualOnce_MissingDestination_DoesNotFallbackOrTransfer()
    {
        using var directory = new TestDirectory();
        var manualFolder = directory.CreateDirectory("B");
        var autoFolder = directory.CreateDirectory("C");
        using var fixture = CreateFixture(
            directory,
            manualFolder,
            autoFolder);
        var viewModel = fixture.ViewModel;
        viewModel.ChooseDestinationCommand.Execute(null);
        Directory.Delete(manualFolder);

        await viewModel.SendAsync();

        Assert.Equal(
            DestinationSelectionState.ManualOnce,
            viewModel.DestinationState);
        Assert.True(viewModel.HasDestinationError);
        Assert.Contains("不存在", viewModel.DestinationError);
        Assert.Contains("重新選擇", viewModel.StatusText);
        Assert.Equal(0, fixture.Transfer.CallCount);
        Assert.Equal(0, fixture.Resolver.ResolveCallCount);
    }

    [Fact]
    public async Task OpenDestination_UsesActualSuccessfulDestinationNotCurrentSelection()
    {
        using var directory = new TestDirectory();
        var successfulFolder = directory.CreateDirectory("成功目的地");
        var otherFolder = directory.CreateDirectory("後來選擇");
        using var fixture = CreateFixture(
            directory,
            successfulFolder,
            directory.CreateDirectory("自動目的地"));
        var viewModel = fixture.ViewModel;

        viewModel.ChooseDestinationCommand.Execute(null);
        await viewModel.SendAsync();
        fixture.Resolver.ManualDestination = otherFolder;
        viewModel.ChooseDestinationCommand.Execute(null);

        Assert.True(viewModel.CanOpenDestination);
        Assert.Equal($"送到：本次：{otherFolder}", viewModel.DestinationText);
        await viewModel.OpenDestinationAsync();

        Assert.Equal(
            successfulFolder,
            Assert.Single(fixture.Launcher.OpenedFolders));
    }

    [Fact]
    public async Task OpenDestination_AllItemsFailed_IsDisabled()
    {
        using var directory = new TestDirectory();
        var successfulFolder = directory.CreateDirectory("先成功");
        var failedFolder = directory.CreateDirectory("後失敗");
        using var fixture = CreateFixture(
            directory,
            successfulFolder,
            directory.CreateDirectory("自動目的地"));
        var viewModel = fixture.ViewModel;

        viewModel.ChooseDestinationCommand.Execute(null);
        await viewModel.SendAsync();
        Assert.True(viewModel.CanOpenDestination);

        fixture.Resolver.ManualDestination = failedFolder;
        viewModel.ChooseDestinationCommand.Execute(null);
        fixture.Transfer.Outcome = TransferOutcome.Failure;
        await viewModel.SendAsync();

        Assert.False(viewModel.CanOpenDestination);
        Assert.False(viewModel.OpenDestinationCommand.CanExecute(null));
        await viewModel.OpenDestinationAsync();
        Assert.Empty(fixture.Launcher.OpenedFolders);
        Assert.Contains("沒有成功", viewModel.StatusText);
    }

    [Fact]
    public async Task OpenDestination_DeletedAfterSuccess_IsDisabledWithoutLaunch()
    {
        using var directory = new TestDirectory();
        var successfulFolder = directory.CreateDirectory("稍後刪除");
        using var fixture = CreateFixture(
            directory,
            successfulFolder,
            directory.CreateDirectory("自動目的地"));
        var viewModel = fixture.ViewModel;

        viewModel.ChooseDestinationCommand.Execute(null);
        await viewModel.SendAsync();
        Assert.True(viewModel.CanOpenDestination);

        Directory.Delete(successfulFolder);
        await viewModel.RefreshMissingStatesAsync();

        Assert.False(viewModel.CanOpenDestination);
        Assert.False(viewModel.OpenDestinationCommand.CanExecute(null));
        await viewModel.OpenDestinationAsync();
        Assert.Empty(fixture.Launcher.OpenedFolders);
        Assert.Contains("不存在", viewModel.StatusText);
    }

    private static ShelfFixture CreateFixture(
        TestDirectory directory,
        string manualFolder,
        string autoFolder)
    {
        var source = directory.CreateFile("來源.txt", "content");
        var settings = new SettingsService(
            Path.Combine(directory.Path, "settings.json"));
        _ = settings.Load();
        var store = new StagingStore();
        _ = store.AddPaths([source]);
        var resolver = new MutableDestinationResolver(
            manualFolder,
            autoFolder);
        var transfer = new ScriptedTransferService();
        var launcher = new RecordingExplorerLauncher();
        var viewModel = new ShelfViewModel(
            store,
            settings,
            transfer,
            resolver,
            new NullIconService(),
            new SilentLogService(),
            launcher);
        return new ShelfFixture(
            viewModel,
            resolver,
            transfer,
            launcher);
    }

    private enum TransferOutcome
    {
        Success,
        Failure,
        Canceled,
        CanceledAfterPartialSuccess
    }

    private sealed class ShelfFixture(
        ShelfViewModel viewModel,
        MutableDestinationResolver resolver,
        ScriptedTransferService transfer,
        RecordingExplorerLauncher launcher) : IDisposable
    {
        public ShelfViewModel ViewModel { get; } = viewModel;

        public MutableDestinationResolver Resolver { get; } = resolver;

        public ScriptedTransferService Transfer { get; } = transfer;

        public RecordingExplorerLauncher Launcher { get; } = launcher;

        public void Dispose()
        {
            ViewModel.Dispose();
        }
    }

    private sealed class MutableDestinationResolver(
        string manualDestination,
        string autoDestination) : IDestinationResolver
    {
        public string ManualDestination { get; set; } = manualDestination;

        public string AutoDestination { get; set; } = autoDestination;

        public int ResolveCallCount { get; private set; }

        public string? CaptureForegroundBeforeShelf() => AutoDestination;

        public void ClearActivationCapture()
        {
        }

        public string? ResolveDestination(string? preferredFolder = null)
        {
            ResolveCallCount++;
            return AutoDestination;
        }

        public string? ChooseFolder(string? initialFolder = null)
        {
            return ManualDestination;
        }
    }

    private sealed class ScriptedTransferService : ITransferService
    {
        public TransferOutcome Outcome { get; set; } = TransferOutcome.Success;

        public int CallCount => Destinations.Count;

        public List<string> Destinations { get; } = [];

        public Task<TransferBatchResult> TransferAsync(
            IReadOnlyList<ShelfItem> items,
            string destinationFolder,
            TransferMode mode,
            Func<TransferConflict, Task<TransferConflictDecision>>? resolveConflict,
            IProgress<TransferProgress>? progress,
            CancellationToken cancellationToken)
        {
            Destinations.Add(destinationFolder);
            if (Outcome == TransferOutcome.Canceled)
            {
                return Task.FromResult(
                    new TransferBatchResult
                    {
                        Results = [],
                        WasCanceled = true
                    });
            }

            var wasCanceled =
                Outcome == TransferOutcome.CanceledAfterPartialSuccess;
            return Task.FromResult(
                new TransferBatchResult
                {
                    Results = items
                        .Select(
                            (item, index) => new TransferResult
                            {
                                Item = item,
                                Success = Outcome == TransferOutcome.Success ||
                                          (wasCanceled && index == 0),
                                WasCanceled = wasCanceled && index > 0,
                                Error = Outcome == TransferOutcome.Failure
                                    ? "模擬失敗"
                                    : null
                            })
                        .ToArray(),
                    WasCanceled = wasCanceled
                });
        }
    }

    private sealed class RecordingExplorerLauncher : IExplorerLauncher
    {
        public List<string> OpenedFolders { get; } = [];

        public void OpenFolder(string path)
        {
            OpenedFolders.Add(path);
        }
    }

    private sealed class NullIconService : IItemIconService
    {
        public System.Windows.Media.ImageSource? LoadIcon(
            string fullPath,
            bool isDirectory)
        {
            return null;
        }
    }

    private sealed class SilentLogService : ILogService
    {
        public string LogPath => string.Empty;

        public void Info(string message)
        {
        }

        public void Error(string context, Exception exception)
        {
        }
    }
}
