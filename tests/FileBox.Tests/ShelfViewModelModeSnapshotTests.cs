using FileBox.Models;
using FileBox.Services;
using FileBox.ViewModels;

namespace FileBox.Tests;

public sealed class ShelfViewModelModeSnapshotTests
{
    [Fact]
    public async Task SendAsync_UsesModeAndKeepSettingCapturedAtStart()
    {
        using var directory = new TestDirectory();
        var source = directory.CreateFile("來源.txt", "content");
        var destination = directory.CreateDirectory("目的地");
        var settings = new SettingsService(
            Path.Combine(directory.Path, "settings.json"));
        _ = settings.Load();
        var store = new StagingStore();
        _ = store.AddPaths([source]);
        var operation = new GatedCopyOperation();
        var viewModel = new ShelfViewModel(
            store,
            settings,
            new TransferService(operation, new SilentLogService()),
            new FixedDestinationResolver(destination),
            new NullIconService(),
            new SilentLogService());

        try
        {
            var sendTask = viewModel.SendAsync();
            await operation.Started.Task.WaitAsync(TimeSpan.FromSeconds(3));

            settings.Update(current =>
            {
                current.DefaultMode = TransferMode.Move;
                current.KeepAfterCopy = false;
            });
            operation.Release.TrySetResult();
            await sendTask.WaitAsync(TimeSpan.FromSeconds(5));

            Assert.Equal(TransferMode.Move, viewModel.Mode);
            Assert.Single(store.Items);
            Assert.Equal("複製成功", Assert.Single(viewModel.LastResults).OutcomeText);
            Assert.Contains("已複製", viewModel.StatusText);
            Assert.DoesNotContain("已移動", viewModel.StatusText);
        }
        finally
        {
            operation.Release.TrySetResult();
            viewModel.Dispose();
        }
    }

    private sealed class GatedCopyOperation : IFileTransferOperation
    {
        public TaskCompletionSource Started { get; } =
            new(TaskCreationOptions.RunContinuationsAsynchronously);

        public TaskCompletionSource Release { get; } =
            new(TaskCreationOptions.RunContinuationsAsynchronously);

        public async Task ExecuteAsync(
            string sourcePath,
            string destinationFolder,
            TransferMode mode,
            CancellationToken cancellationToken)
        {
            Started.TrySetResult();
            await Release.Task;
            File.Copy(
                sourcePath,
                Path.Combine(destinationFolder, Path.GetFileName(sourcePath)));
        }
    }

    private sealed class FixedDestinationResolver : IDestinationResolver
    {
        private readonly string _destination;

        public FixedDestinationResolver(string destination)
        {
            _destination = destination;
        }

        public string? CaptureForegroundBeforeShelf() => _destination;

        public void ClearActivationCapture()
        {
        }

        public string? ResolveDestination(string? preferredFolder = null) =>
            _destination;

        public string? ChooseFolder(string? initialFolder = null) =>
            _destination;
    }

    private sealed class NullIconService : IItemIconService
    {
        public System.Windows.Media.ImageSource? LoadIcon(
            string fullPath,
            bool isDirectory) => null;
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
