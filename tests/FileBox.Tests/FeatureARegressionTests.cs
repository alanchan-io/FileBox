using FileBox;
using FileBox.Models;
using FileBox.Services;
using FileBox.ViewModels;

namespace FileBox.Tests;

public sealed class FeatureARegressionTests
{
    [Fact]
    public void AutoShowSettingAndTriggerService_AreRemoved()
    {
        Assert.Null(typeof(AppSettings).GetProperty("AutoShow"));
        Assert.Null(typeof(SettingsViewModel).GetProperty("AutoShow"));
        Assert.Null(typeof(App).Assembly.GetType(
            "FileBox.Services.TriggerService"));
        Assert.Null(typeof(App).Assembly.GetType(
            "FileBox.Services.ExplorerPeekDecisionEngine"));
    }

    [Fact]
    public void SettingsAndShelfText_DoNotPromiseAutomaticPeek()
    {
        var settingsXaml = File.ReadAllText(
            FindRepositoryFile(@"src\FileBox\Views\SettingsWindow.xaml"));
        var shelfXaml = File.ReadAllText(
            FindRepositoryFile(@"src\FileBox\Views\ShelfWindow.xaml"));

        Assert.DoesNotContain("AutoShow", settingsXaml);
        Assert.DoesNotContain("自動顯示", settingsXaml);
        Assert.DoesNotContain("選取後會自動", shelfXaml);
    }

    [Fact]
    public void LegacyAutoShowJson_IsIgnoredWithoutCrash()
    {
        using var directory = new TestDirectory();
        var path = Path.Combine(directory.Path, "settings.json");
        File.WriteAllText(
            path,
            """
            {
              "autoShow": false,
              "defaultMode": "move",
              "keepAfterCopy": false
            }
            """);

        var settings = new SettingsService(path).Load();

        Assert.Equal(TransferMode.Move, settings.DefaultMode);
        Assert.False(settings.KeepAfterCopy);
        Assert.False(settings.SendToPromptShown);
    }

    [Fact]
    public async Task ExternalAdd_UsesSameDeduplicationAndLimitAsDrop()
    {
        using var directory = new TestDirectory();
        var first = directory.CreateFile("第一.txt");
        var second = directory.CreateFile("第二.txt");
        var settings = new SettingsService(
            Path.Combine(directory.Path, "settings.json"));
        _ = settings.Load();
        var store = new StagingStore();
        var viewModel = new ShelfViewModel(
            store,
            settings,
            new Core.Tests.NoOpTransferService(),
            new Core.Tests.FixedDestinationResolver(directory.Path),
            new Core.Tests.NullIconService(),
            new Core.Tests.SilentLogService());

        var result = await viewModel.AddExternalPathsAsync(
            [first, first, second, Path.Combine(directory.Path, "無效.txt")]);

        Assert.Equal(2, result.AddedCount);
        Assert.Equal(1, result.DuplicateCount);
        Assert.Equal(1, result.InvalidCount);
        Assert.Contains("已加入 2 個項目", viewModel.StatusText);
        viewModel.Dispose();
    }

    private static string FindRepositoryFile(string relativePath)
    {
        var directory = new DirectoryInfo(AppContext.BaseDirectory);
        while (directory is not null)
        {
            if (File.Exists(Path.Combine(directory.FullName, "FileBox.sln")))
            {
                return Path.Combine(directory.FullName, relativePath);
            }

            directory = directory.Parent;
        }

        throw new DirectoryNotFoundException("Repository root not found.");
    }
}

file static class Core
{
    public static class Tests
    {
        public sealed class NoOpTransferService : ITransferService
        {
            public Task<TransferBatchResult> TransferAsync(
                IReadOnlyList<ShelfItem> items,
                string destinationFolder,
                TransferMode mode,
                Func<TransferConflict, Task<TransferConflictDecision>>? resolveConflict,
                IProgress<TransferProgress>? progress,
                CancellationToken cancellationToken)
            {
                return Task.FromResult(new TransferBatchResult
                {
                    Results = []
                });
            }
        }

        public sealed class FixedDestinationResolver : IDestinationResolver
        {
            private readonly string _folder;

            public FixedDestinationResolver(string folder)
            {
                _folder = folder;
            }

            public string? CaptureForegroundBeforeShelf() => _folder;

            public void ClearActivationCapture()
            {
            }

            public string? ResolveDestination(string? preferredFolder = null) =>
                _folder;

            public string? ChooseFolder(string? initialFolder = null) =>
                _folder;
        }

        public sealed class NullIconService : IItemIconService
        {
            public System.Windows.Media.ImageSource? LoadIcon(
                string fullPath,
                bool isDirectory) => null;
        }

        public sealed class SilentLogService : ILogService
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
}
