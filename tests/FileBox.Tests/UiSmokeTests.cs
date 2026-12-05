using System.Windows.Threading;
using System.Windows.Interop;
using System.Windows;
using System.Windows.Input;
using FileBox.Interop;
using FileBox.Models;
using FileBox.Services;
using FileBox.ViewModels;
using FileBox.Views;
using Xunit.Abstractions;

namespace FileBox.Tests;

public sealed class UiSmokeTests : IClassFixture<WpfUiTestHost>
{
    private readonly ITestOutputHelper _output;
    private readonly WpfUiTestHost _host;

    public UiSmokeTests(
        ITestOutputHelper output,
        WpfUiTestHost host)
    {
        _output = output;
        _host = host;
    }

    [Fact]
    public void Windows_ComposeAndLayoutWithoutBindingOrXamlExceptions()
    {
        Exception? failure = null;
        string? expandedMeasurement = null;
        string? collapsedMeasurement = null;
        var stage = "not-started";
        using var directory = new TestDirectory();
        _host.Invoke(() =>
        {
            var app = _host.Application;
            DispatcherUnhandledExceptionEventHandler? dispatcherExceptionHandler = null;
            dispatcherExceptionHandler = (_, args) =>
            {
                args.Handled = true;
                failure ??= args.Exception;
            };
            app.DispatcherUnhandledException += dispatcherExceptionHandler;
            try
            {
                stage = "create-services";
                var settingsService = new SettingsService(
                    Path.Combine(directory.Path, "settings.json"));
                _ = settingsService.Load();
                var store = new StagingStore();
                var missingPath = directory.CreateFile("顯示時失效.txt");
                _ = store.AddPaths([missingPath]);
                File.Delete(missingPath);
                var shelfViewModel = new ShelfViewModel(
                    store,
                    settingsService,
                    new TransferService(
                        new NoOpTransferOperation(),
                        new SilentLogService()),
                    new FixedDestinationResolver(),
                    new NullIconService(),
                    new SilentLogService());
                var shelf = new ShelfWindow(shelfViewModel)
                {
                    Opacity = 0
                };
                stage = "shelf-show";
                shelf.ShowExpanded();
                shelf.UpdateLayout();
                PumpDispatcherFor(TimeSpan.FromMilliseconds(1000));
                Assert.True(Assert.Single(shelfViewModel.Items).IsMissing);
                Assert.True(shelf.IsExpanded);
                var shelfHandle = new WindowInteropHelper(shelf).Handle;
                var extendedStyle = NativeMethods.GetWindowLongPtr(
                    shelfHandle,
                    NativeMethods.GwlExStyle).ToInt64();
                Assert.NotEqual(nint.Zero, shelfHandle);
                Assert.True((extendedStyle & NativeMethods.WsExToolWindow) != 0);
                Assert.True((extendedStyle & NativeMethods.WsExAppWindow) == 0);
                Assert.True(shelf.Topmost);
                Assert.False(shelf.ShowInTaskbar);
                Assert.False(shelf.ShowActivated);
                var destinationMenuButton =
                    Assert.IsType<System.Windows.Controls.Button>(
                        shelf.FindName("DestinationMenuButton"));
                Assert.NotNull(destinationMenuButton.ContextMenu);
                var destinationMenuHeaders = destinationMenuButton
                    .ContextMenu.Items
                    .OfType<System.Windows.Controls.MenuItem>()
                    .Select(item => item.Header?.ToString())
                    .ToArray();
                Assert.Contains("跟隨目前資料夾", destinationMenuHeaders);
                Assert.Contains("選擇資料夾…", destinationMenuHeaders);
                Assert.Contains("保持鎖定", destinationMenuHeaders);
                var openDestinationButton =
                    Assert.IsType<System.Windows.Controls.Button>(
                        shelf.FindName("OpenDestinationButton"));
                Assert.Equal("開啟目的地", openDestinationButton.Content);
                Assert.True(NativeMethods.GetWindowRect(shelfHandle, out var windowRect));
                var monitor = NativeMethods.MonitorFromWindow(
                    shelfHandle,
                    NativeMethods.MonitorDefaultToNearest);
                var monitorInfo = NativeMethods.MonitorInfo.Create();
                Assert.True(NativeMethods.GetMonitorInfo(monitor, ref monitorInfo));
                Assert.InRange(
                    windowRect.Left,
                    monitorInfo.Work.Left,
                    monitorInfo.Work.Right - (windowRect.Right - windowRect.Left));
                Assert.True(windowRect.Right <= monitorInfo.Work.Right);
                Assert.True(windowRect.Top >= monitorInfo.Work.Top);
                Assert.True(windowRect.Bottom <= monitorInfo.Work.Bottom);
                expandedMeasurement =
                    $"dpi={NativeMethods.GetDpiForWindow(shelfHandle)}; " +
                    $"work={monitorInfo.Work.Left},{monitorInfo.Work.Top},{monitorInfo.Work.Right},{monitorInfo.Work.Bottom}; " +
                    $"rect={windowRect.Left},{windowRect.Top},{windowRect.Right},{windowRect.Bottom}";

                shelf.HideShelf();
                stage = "shelf-collapse";
                shelf.CollapseShelf();
                PumpDispatcherFor(TimeSpan.FromMilliseconds(250));
                Assert.True(NativeMethods.GetWindowRect(shelfHandle, out var collapsedRect));
                Assert.True(collapsedRect.Left >= monitorInfo.Work.Left);
                Assert.True(collapsedRect.Right <= monitorInfo.Work.Right);
                Assert.True(collapsedRect.Top >= monitorInfo.Work.Top);
                Assert.True(collapsedRect.Bottom <= monitorInfo.Work.Bottom);
                collapsedMeasurement =
                    $"dpi={NativeMethods.GetDpiForWindow(shelfHandle)}; " +
                    $"work={monitorInfo.Work.Left},{monitorInfo.Work.Top},{monitorInfo.Work.Right},{monitorInfo.Work.Bottom}; " +
                    $"rect={collapsedRect.Left},{collapsedRect.Top},{collapsedRect.Right},{collapsedRect.Bottom}";

                var settingsViewModel = new SettingsViewModel(
                    settingsService,
                    new FixedStartupService());
                var settings = new SettingsWindow(settingsViewModel)
                {
                    Opacity = 0
                };
                stage = "settings-show";
                settings.Show();
                settings.UpdateLayout();
                settings.Close();

                var conflict = new ConflictWindow(new TransferConflict(
                    new ShelfItem
                    {
                        FullPath = Path.Combine(directory.Path, "來源.txt")
                    },
                    Path.Combine(directory.Path, "來源.txt"),
                    Path.Combine(directory.Path, "目的地", "來源.txt")))
                {
                    Opacity = 0
                };
                stage = "conflict-show";
                conflict.Show();
                conflict.UpdateLayout();
                conflict.Close();

                var backupPath = Path.Combine(
                    directory.Path,
                    ".檔案.txt.filebox-backup-test");
                File.WriteAllText(backupPath, "old");
                var journal = new TransferJournal
                {
                    Id = Guid.NewGuid(),
                    SourcePath = Path.Combine(directory.Path, "來源.txt"),
                    DestinationFolder = directory.Path,
                    DestinationPath = Path.Combine(directory.Path, "檔案.txt"),
                    BackupPath = backupPath,
                    Phase = TransferJournalPhase.Transferring,
                    UpdatedAt = DateTimeOffset.Now
                };
                var recovery = new RecoveryWindow(
                [
                    new TransferRecoveryCandidate(
                        journal,
                        [backupPath],
                        [],
                        [])
                ])
                {
                    Opacity = 0
                };
                stage = "recovery-show";
                recovery.Show();
                recovery.UpdateLayout();
                recovery.Close();
                Assert.Equal(
                    RecoveryDialogChoice.Close,
                    recovery.Choice);
                Assert.False(
                    RecoveryDialogPolicy.ShouldAcknowledgeKeep(
                        recovery.Choice));

                PumpDispatcherFor(TimeSpan.FromMilliseconds(200));
                stage = "close-shelf";
                shelf.PrepareForShutdown();
                shelf.Close();
                shelfViewModel.Dispose();
                stage = "completed";
            }
            catch (Exception ex)
            {
                failure = ex;
            }
            finally
            {
                app.DispatcherUnhandledException -= dispatcherExceptionHandler;
            }
        });
        _output.WriteLine($"ui-stage={stage}");

        Assert.Null(failure);
        if (expandedMeasurement is not null)
        {
            _output.WriteLine($"expanded actual: {expandedMeasurement}");
        }

        if (collapsedMeasurement is not null)
        {
            _output.WriteLine($"collapsed actual: {collapsedMeasurement}");
        }
    }

    [Fact]
    public void CollapsedShelf_RotatedTextAndBadgeFitWithinWindow()
    {
        using var directory = new TestDirectory();
        string? collapsedMeasurement = null;
        _host.Invoke(() =>
        {
            var settings = new SettingsService(
                Path.Combine(directory.Path, "settings.json"));
            _ = settings.Load();
            var viewModel = new ShelfViewModel(
                new StagingStore(),
                settings,
                new TransferService(
                    new NoOpTransferOperation(),
                    new SilentLogService()),
                new FixedDestinationResolver(),
                new NullIconService(),
                new SilentLogService());
            var shelf = new ShelfWindow(viewModel)
            {
                Opacity = 0
            };
            try
            {
                shelf.CollapseShelf();
                shelf.UpdateLayout();
                PumpDispatcherFor(TimeSpan.FromMilliseconds(300));

                Assert.False(shelf.IsExpanded);
                Assert.Equal(44, shelf.Width, precision: 3);
                Assert.Equal(104, shelf.Height, precision: 3);
                collapsedMeasurement = AssertCollapsedContentFits(shelf);
                var collapsedHandle =
                    new WindowInteropHelper(shelf).Handle;
                Assert.NotEqual(nint.Zero, collapsedHandle);
                Assert.True(
                    NativeMethods.GetWindowRect(
                        collapsedHandle,
                        out var collapsedWindowRect));
                collapsedMeasurement +=
                    $"; hwnd={collapsedWindowRect.Right - collapsedWindowRect.Left}" +
                    $"x{collapsedWindowRect.Bottom - collapsedWindowRect.Top}" +
                    $"; dpi={NativeMethods.GetDpiForWindow(collapsedHandle)}";

                shelf.ShowExpanded();
                shelf.UpdateLayout();
                PumpDispatcherFor(TimeSpan.FromMilliseconds(400));
                Assert.True(shelf.IsExpanded);
                Assert.True(shelf.Width > 300);

                shelf.CollapseShelf();
                shelf.UpdateLayout();
                PumpDispatcherFor(TimeSpan.FromMilliseconds(400));
                Assert.False(shelf.IsExpanded);
                AssertCollapsedContentFits(shelf);
            }
            finally
            {
                shelf.PrepareForShutdown();
                shelf.Close();
                viewModel.Dispose();
            }
        });
        Assert.NotNull(collapsedMeasurement);
        _output.WriteLine(collapsedMeasurement);
    }

    [Fact]
    public void UserDialogService_UsesCorrectOverloadForNullAndVisibleOwner()
    {
        _host.Invoke(() =>
        {
            var backend = new RecordingUserDialogBackend();
            var service = new UserDialogService(backend);

            var unownedResult = service.Show(
                owner: null,
                "測試訊息",
                "FileBox 測試",
                MessageBoxButton.OK,
                MessageBoxImage.Information,
                MessageBoxResult.OK);

            Assert.Equal(MessageBoxResult.OK, unownedResult);
            Assert.Equal(1, backend.UnownedCallCount);
            Assert.Equal(0, backend.OwnedCallCount);

            var owner = new Window
            {
                Width = 160,
                Height = 100,
                WindowStyle = WindowStyle.ToolWindow,
                ShowInTaskbar = false,
                Opacity = 0
            };
            try
            {
                owner.Show();
                var ownedResult = service.Show(
                    owner,
                    "測試訊息",
                    "FileBox 測試",
                    MessageBoxButton.OK,
                    MessageBoxImage.Information,
                    MessageBoxResult.OK);

                Assert.Equal(MessageBoxResult.OK, ownedResult);
                Assert.Equal(1, backend.UnownedCallCount);
                Assert.Equal(1, backend.OwnedCallCount);
                Assert.Same(owner, backend.LastOwner);
            }
            finally
            {
                owner.Close();
            }
        });
    }

    [Fact]
    public void SendToFirstRunPromptService_HiddenShelf_UsesNullOwner()
    {
        using var directory = new TestDirectory();
        _host.Invoke(() =>
        {
            var shelfWindow = new Window
            {
                Width = 160,
                Height = 100,
                WindowStyle = WindowStyle.ToolWindow,
                ShowInTaskbar = false,
                Opacity = 0
            };
            try
            {
                Assert.False(shelfWindow.IsVisible);
                var settings = new SettingsService(
                    Path.Combine(directory.Path, "settings.json"));
                _ = settings.Load();
                var dialogs = new RecordingFirstRunDialogService();
                var service = new SendToFirstRunPromptService(
                    settings,
                    new UninstalledShortcutService(),
                    dialogs,
                    new SilentLogService());

                var result = service.PromptIfNeeded(shelfWindow);

                Assert.True(result.PromptWasShown);
                Assert.Null(Assert.Single(dialogs.Owners));
            }
            finally
            {
                shelfWindow.Close();
            }
        });
    }

    [Fact]
    public void SendToFirstRunPromptService_VisibleOwner_PassesSameOwnerToDialog()
    {
        using var directory = new TestDirectory();
        _host.Invoke(() =>
        {
            var owner = new Window
            {
                Width = 160,
                Height = 100,
                WindowStyle = WindowStyle.ToolWindow,
                ShowInTaskbar = false,
                Opacity = 0
            };
            try
            {
                owner.Show();
                PumpDispatcherFor(TimeSpan.FromMilliseconds(50));
                Assert.True(owner.IsVisible);

                var settings = new SettingsService(
                    Path.Combine(directory.Path, "settings.json"));
                _ = settings.Load();
                var dialogs = new RecordingFirstRunDialogService();
                var service = new SendToFirstRunPromptService(
                    settings,
                    new UninstalledShortcutService(),
                    dialogs,
                    new SilentLogService());

                var result = service.PromptIfNeeded(owner);

                Assert.True(result.PromptWasShown);
                Assert.Same(owner, Assert.Single(dialogs.Owners));
            }
            finally
            {
                owner.Close();
            }
        });
    }

    [Fact]
    public void WpfUserDialogBackend_RoutesEachOverloadToMatchingMessageBoxApi()
    {
        _host.Invoke(() =>
        {
            var api = new RecordingMessageBoxApi();
            var backend = new WpfUserDialogBackend(api);

            var unownedResult = backend.Show(
                "測試訊息",
                "FileBox 測試",
                MessageBoxButton.OK,
                MessageBoxImage.Information,
                MessageBoxResult.OK);

            Assert.Equal(MessageBoxResult.OK, unownedResult);
            Assert.Equal(1, api.UnownedCallCount);
            Assert.Equal(0, api.OwnedCallCount);

            var owner = new Window();
            var ownedResult = backend.Show(
                owner,
                "測試訊息",
                "FileBox 測試",
                MessageBoxButton.OK,
                MessageBoxImage.Information,
                MessageBoxResult.OK);

            Assert.Equal(MessageBoxResult.OK, ownedResult);
            Assert.Equal(1, api.UnownedCallCount);
            Assert.Equal(1, api.OwnedCallCount);
            Assert.Same(owner, api.LastOwner);
        });
    }

    [Fact]
    public void ShelfWindow_PointerDownBeforeActivation_CapturesForegroundBForSend()
    {
        using var directory = new TestDirectory();
        Exception? failure = null;
        var stage = "not-started";
        _host.Invoke(() =>
        {
            Window? activationHost = null;
            ShelfWindow? shelf = null;
            ShelfViewModel? shelfViewModel = null;
            try
            {
                stage = "create-services";
                var folderA = directory.CreateDirectory("A");
                var folderB = directory.CreateDirectory("B");
                var selection = new MutableExplorerSelectionService
                {
                    ForegroundContext = new ExplorerContext(
                        new nint(1),
                        folderA,
                        [])
                };
                var pickerCalls = 0;
                var resolver = new DestinationResolver(selection, _ =>
                {
                    pickerCalls++;
                    return null;
                });
                Assert.Equal(folderA, resolver.CaptureForegroundBeforeShelf());

                selection.ForegroundContext = new ExplorerContext(
                    new nint(2),
                    folderB,
                    []);
                var settingsService = new SettingsService(
                    Path.Combine(directory.Path, "settings.json"));
                _ = settingsService.Load();
                var store = new StagingStore();
                var sourcePath = directory.CreateFile("來源.txt");
                _ = store.AddPaths([sourcePath]);
                var transferService = new RecordingTransferService();
                shelfViewModel = new ShelfViewModel(
                    store,
                    settingsService,
                    transferService,
                    resolver,
                    new NullIconService(),
                    new SilentLogService());
                var interactionStartedCount = 0;
                var activationClearCount = 0;
                shelf = new ShelfWindow(shelfViewModel)
                {
                    Opacity = 0
                };
                shelf.UserInteractionStarted += (_, _) =>
                {
                    interactionStartedCount++;
                    _ = resolver.CaptureForegroundBeforeShelf();
                };
                shelf.UserActivated += (_, _) =>
                {
                    activationClearCount++;
                    resolver.ClearActivationCapture();
                };
                shelf.UserInteractionEnded += (_, _) =>
                    resolver.ClearActivationCapture();

                stage = "show-shelf-inactive";
                activationHost = new Window
                {
                    Width = 160,
                    Height = 100,
                    WindowStyle = WindowStyle.ToolWindow,
                    ShowInTaskbar = false,
                    Opacity = 0
                };
                activationHost.Show();
                activationHost.Activate();
                Assert.True(
                    PumpDispatcherUntil(
                        () => activationHost.IsActive,
                        TimeSpan.FromSeconds(3)),
                    "啟用測試宿主花費過久。");
                shelf.ShowExpanded();
                shelf.UpdateLayout();
                PumpDispatcherFor(TimeSpan.FromMilliseconds(100));
                Assert.False(shelf.IsActive);

                stage = "pointer-down-before-activation";
                shelf.RaiseEvent(
                    new MouseButtonEventArgs(
                        Mouse.PrimaryDevice,
                        Environment.TickCount,
                        MouseButton.Left)
                    {
                        RoutedEvent = UIElement.PreviewMouseDownEvent
                    });
                Assert.Equal(1, interactionStartedCount);

                stage = "activate-after-pointer-down";
                shelf.Activate();
                Assert.True(
                    PumpDispatcherUntil(
                        () => shelf.IsActive,
                        TimeSpan.FromSeconds(3)),
                    "暫存架未在時限內取得 activation。");
                Assert.Equal(0, activationClearCount);

                stage = "send-with-fixed-pointer";
                selection.ForegroundContext = null;
                shelfViewModel.SendCommand.Execute(null);
                Assert.True(
                    PumpDispatcherUntil(
                        () => transferService.LastDestination is not null,
                        TimeSpan.FromSeconds(3)),
                    "送出流程未解析目的地。");
                Assert.Equal(folderB, transferService.LastDestination);
                Assert.NotEqual(folderA, transferService.LastDestination);
                Assert.Equal(0, pickerCalls);
                stage = "completed";
            }
            catch (Exception ex)
            {
                failure = ex;
            }
            finally
            {
                if (shelf is not null)
                {
                    shelf.PrepareForShutdown();
                    shelf.Close();
                }

                shelfViewModel?.Dispose();
                activationHost?.Close();
            }
        });

        Assert.True(
            failure is null,
            $"UI activation test failed at {stage}: {failure}");
    }

    [Fact]
    public void ShelfWindow_ActivationWithoutPointerCapture_ClearsStaleDestination()
    {
        using var directory = new TestDirectory();
        Exception? failure = null;
        var stage = "not-started";
        _host.Invoke(() =>
        {
            Window? activationHost = null;
            ShelfWindow? shelf = null;
            ShelfViewModel? shelfViewModel = null;
            try
            {
                stage = "create-services";
                var staleFolder = directory.CreateDirectory("舊目的地");
                var pickedFolder = directory.CreateDirectory("選擇器目的地");
                var selection = new MutableExplorerSelectionService
                {
                    ForegroundContext = new ExplorerContext(
                        new nint(1),
                        staleFolder,
                        [])
                };
                var pickerCalls = 0;
                var resolver = new DestinationResolver(selection, _ =>
                {
                    pickerCalls++;
                    return pickedFolder;
                });
                Assert.Equal(
                    staleFolder,
                    resolver.CaptureForegroundBeforeShelf());

                var settingsService = new SettingsService(
                    Path.Combine(directory.Path, "settings.json"));
                _ = settingsService.Load();
                var store = new StagingStore();
                var sourcePath = directory.CreateFile("來源.txt");
                _ = store.AddPaths([sourcePath]);
                var transferService = new RecordingTransferService();
                shelfViewModel = new ShelfViewModel(
                    store,
                    settingsService,
                    transferService,
                    resolver,
                    new NullIconService(),
                    new SilentLogService());
                var activationClearCount = 0;
                shelf = new ShelfWindow(shelfViewModel)
                {
                    Opacity = 0
                };
                shelf.UserActivated += (_, _) =>
                {
                    activationClearCount++;
                    resolver.ClearActivationCapture();
                };

                stage = "show-and-activate-without-pointer";
                activationHost = new Window
                {
                    Width = 160,
                    Height = 100,
                    WindowStyle = WindowStyle.ToolWindow,
                    ShowInTaskbar = false,
                    Opacity = 0
                };
                activationHost.Show();
                activationHost.Activate();
                Assert.True(
                    PumpDispatcherUntil(
                        () => activationHost.IsActive,
                        TimeSpan.FromSeconds(3)),
                    "啟用測試宿主花費過久。");
                shelf.ShowExpanded();
                shelf.UpdateLayout();
                Assert.False(shelf.IsActive);
                shelf.Activate();
                Assert.True(
                    PumpDispatcherUntil(
                        () => shelf.IsActive,
                        TimeSpan.FromSeconds(3)),
                    "暫存架未在時限內取得 activation。");
                Assert.Equal(1, activationClearCount);

                stage = "send-without-current-explorer";
                selection.ForegroundContext = null;
                shelfViewModel.SendCommand.Execute(null);
                Assert.True(
                    PumpDispatcherUntil(
                        () => transferService.LastDestination is not null,
                        TimeSpan.FromSeconds(3)),
                    "送出流程未解析目的地。");
                Assert.Equal(pickedFolder, transferService.LastDestination);
                Assert.NotEqual(staleFolder, transferService.LastDestination);
                Assert.Equal(1, pickerCalls);
                stage = "completed";
            }
            catch (Exception ex)
            {
                failure = ex;
            }
            finally
            {
                if (shelf is not null)
                {
                    shelf.PrepareForShutdown();
                    shelf.Close();
                }

                shelfViewModel?.Dispose();
                activationHost?.Close();
            }
        });

        Assert.True(
            failure is null,
            $"UI activation test failed at {stage}: {failure}");
    }

    private static void PumpDispatcherFor(TimeSpan duration)
    {
        var frame = new DispatcherFrame();
        var timer = new DispatcherTimer(
            DispatcherPriority.ApplicationIdle)
        {
            Interval = duration
        };
        timer.Tick += (_, _) =>
        {
            timer.Stop();
            frame.Continue = false;
        };
        timer.Start();
        Dispatcher.PushFrame(frame);
    }

    private static bool PumpDispatcherUntil(
        Func<bool> condition,
        TimeSpan timeout)
    {
        var deadline = DateTime.UtcNow + timeout;
        while (!condition() && DateTime.UtcNow < deadline)
        {
            PumpDispatcherFor(TimeSpan.FromMilliseconds(25));
        }

        return condition();
    }

    private static string AssertCollapsedContentFits(ShelfWindow shelf)
    {
        shelf.UpdateLayout();
        var panel = Assert.IsType<System.Windows.Controls.Border>(
            shelf.FindName("CollapsedPanel"));
        var title = Assert.IsType<System.Windows.Controls.TextBlock>(
            shelf.FindName("CollapsedTitle"));
        var hint = Assert.IsType<System.Windows.Controls.TextBlock>(
            shelf.FindName("CollapsedHint"));
        var badge = Assert.IsType<System.Windows.Controls.Border>(
            shelf.FindName("CollapsedCountBadge"));
        var naturalTitleHeight = MeasureNaturalRotatedTextHeight(title);
        var naturalHintHeight = MeasureNaturalRotatedTextHeight(hint);
        var transformedTitleHeight = MeasureTransformedHeight(title, panel);
        var transformedHintHeight = MeasureTransformedHeight(hint, panel);
        var badgeLayoutHeight =
            badge.ActualHeight + badge.Margin.Top + badge.Margin.Bottom;

        Assert.True(panel.ActualWidth >= 32 - 0.1);
        Assert.True(
            panel.ActualHeight - panel.BorderThickness.Top -
            panel.BorderThickness.Bottom >=
            naturalTitleHeight + badgeLayoutHeight + naturalHintHeight,
            $"Collapsed panel is too short. panel={panel.ActualHeight}, " +
            $"title={naturalTitleHeight}, badge={badgeLayoutHeight}, " +
            $"hint={naturalHintHeight}.");
        Assert.True(
            transformedTitleHeight + 0.5 >= naturalTitleHeight,
            $"Collapsed title is clipped. actual={transformedTitleHeight}, " +
            $"natural={naturalTitleHeight}.");
        Assert.True(
            transformedHintHeight + 0.5 >= naturalHintHeight,
            $"Collapsed hint is clipped. actual={transformedHintHeight}, " +
            $"natural={naturalHintHeight}.");
        return $"collapsed: window={shelf.Width}x{shelf.Height}; " +
               $"panel={panel.ActualWidth}x{panel.ActualHeight}; " +
               $"title={transformedTitleHeight:0.##}/{naturalTitleHeight:0.##}; " +
               $"badge={badgeLayoutHeight:0.##}; " +
               $"hint={transformedHintHeight:0.##}/{naturalHintHeight:0.##}";
    }

    private static double MeasureTransformedHeight(
        FrameworkElement element,
        System.Windows.Media.Visual ancestor)
    {
        var bounds = element
            .TransformToAncestor(ancestor)
            .TransformBounds(
                new System.Windows.Rect(
                    new System.Windows.Point(0, 0),
                    element.RenderSize));
        return bounds.Height;
    }

    private static double MeasureNaturalRotatedTextHeight(
        System.Windows.Controls.TextBlock source)
    {
        var clone = new System.Windows.Controls.TextBlock
        {
            Text = source.Text,
            FontFamily = source.FontFamily,
            FontSize = source.FontSize,
            FontStyle = source.FontStyle,
            FontWeight = source.FontWeight,
            FontStretch = source.FontStretch,
            LayoutTransform =
                new System.Windows.Media.RotateTransform(90)
        };
        clone.Measure(new System.Windows.Size(
            double.PositiveInfinity,
            double.PositiveInfinity));
        return clone.DesiredSize.Height;
    }

    private sealed class NoOpTransferOperation : IFileTransferOperation
    {
        public Task ExecuteAsync(
            string sourcePath,
            string destinationFolder,
            TransferMode mode,
            CancellationToken cancellationToken)
        {
            return Task.CompletedTask;
        }
    }

    private sealed class FixedDestinationResolver : IDestinationResolver
    {
        public string? CaptureForegroundBeforeShelf() => null;

        public void ClearActivationCapture()
        {
        }

        public string? ResolveDestination(string? preferredFolder = null)
        {
            return Path.GetDirectoryName(preferredFolder) ?? preferredFolder;
        }

        public string? ChooseFolder(string? initialFolder = null)
        {
            return initialFolder;
        }
    }

    private sealed class RecordingTransferService : ITransferService
    {
        public string? LastDestination { get; private set; }

        public Task<TransferBatchResult> TransferAsync(
            IReadOnlyList<ShelfItem> items,
            string destinationFolder,
            TransferMode mode,
            Func<TransferConflict, Task<TransferConflictDecision>>? resolveConflict,
            IProgress<TransferProgress>? progress,
            CancellationToken cancellationToken)
        {
            LastDestination = destinationFolder;
            return Task.FromResult(
                new TransferBatchResult
                {
                    Results = []
                });
        }
    }

    private sealed class MutableExplorerSelectionService :
        IExplorerSelectionService
    {
        public ExplorerContext? LastExplorerContext { get; set; }

        public ExplorerContext? ForegroundContext { get; set; }

        public ExplorerContext? ReadForegroundSelection()
        {
            return ForegroundContext;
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

    private sealed class FixedStartupService : IStartupService
    {
        public bool HasRegistration() => false;

        public bool IsEnabled() => false;

        public void SetEnabled(bool enabled)
        {
        }
    }

    private sealed class RecordingUserDialogBackend : IUserDialogBackend
    {
        public int UnownedCallCount { get; private set; }

        public int OwnedCallCount { get; private set; }

        public Window? LastOwner { get; private set; }

        public MessageBoxResult Show(
            string message,
            string caption,
            MessageBoxButton button,
            MessageBoxImage image,
            MessageBoxResult defaultResult)
        {
            UnownedCallCount++;
            return defaultResult;
        }

        public MessageBoxResult Show(
            Window owner,
            string message,
            string caption,
            MessageBoxButton button,
            MessageBoxImage image,
            MessageBoxResult defaultResult)
        {
            OwnedCallCount++;
            LastOwner = owner;
            return defaultResult;
        }
    }

    private sealed class RecordingMessageBoxApi : IMessageBoxApi
    {
        public int UnownedCallCount { get; private set; }

        public int OwnedCallCount { get; private set; }

        public Window? LastOwner { get; private set; }

        public MessageBoxResult Show(
            string message,
            string caption,
            MessageBoxButton button,
            MessageBoxImage image,
            MessageBoxResult defaultResult)
        {
            UnownedCallCount++;
            return defaultResult;
        }

        public MessageBoxResult Show(
            Window owner,
            string message,
            string caption,
            MessageBoxButton button,
            MessageBoxImage image,
            MessageBoxResult defaultResult)
        {
            OwnedCallCount++;
            LastOwner = owner;
            return defaultResult;
        }
    }

    private sealed class RecordingFirstRunDialogService : IUserDialogService
    {
        public List<Window?> Owners { get; } = [];

        public MessageBoxResult Show(
            Window? owner,
            string message,
            string caption,
            MessageBoxButton button,
            MessageBoxImage image,
            MessageBoxResult defaultResult)
        {
            Owners.Add(owner);
            return MessageBoxResult.No;
        }
    }

    private sealed class UninstalledShortcutService : ISendToShortcutService
    {
        public string ShortcutPath => string.Empty;

        public bool IsInstalled() => false;

        public void Install()
        {
        }

        public void Remove()
        {
        }
    }
}
