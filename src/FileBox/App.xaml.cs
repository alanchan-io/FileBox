using System.Windows.Threading;
using FileBox.Models;
using FileBox.Services;
using FileBox.ViewModels;
using FileBox.Views;

namespace FileBox;

public partial class App : System.Windows.Application
{
    private SingleInstanceService? _singleInstance;
    private FileLogService? _log;
    private SettingsService? _settings;
    private StartupService? _startup;
    private StagingStore? _store;
    private TrayService? _tray;
    private HotkeyService? _hotkey;
    private ShelfViewModel? _shelfViewModel;
    private ShelfWindow? _shelfWindow;
    private SettingsWindow? _settingsWindow;
    private ExplorerSelectionService? _selectionService;
    private DestinationResolver? _destinationResolver;
    private TransferJournalStore? _journalStore;
    private TransferRecoveryService? _recoveryService;
    private SendToShortcutService? _sendToShortcutService;
    private bool _exiting;
    private int _fatalDialogShown;
    private CommandLineLaunchRequest _launchRequest = CommandLineLaunchRequest.Empty;

    protected override async void OnStartup(System.Windows.StartupEventArgs e)
    {
        CommandLineParseResult parsed;
        try
        {
            parsed = CommandLineParser.Parse(e.Args);
        }
        catch (Exception)
        {
            parsed = CommandLineParseResult.Failure(
                "啟動參數解析失敗，請確認參數格式。");
        }

        if (!parsed.Success)
        {
            base.OnStartup(e);
            System.Windows.MessageBox.Show(
                parsed.Error,
                "FileBox 啟動參數錯誤",
                System.Windows.MessageBoxButton.OK,
                System.Windows.MessageBoxImage.Error);
            Shutdown(2);
            return;
        }

        _launchRequest = parsed.Request;
        base.OnStartup(e);
        RegisterExceptionHandlers();

        try
        {
            _log = new FileLogService();
            _singleInstance = new SingleInstanceService();
            if (!_singleInstance.IsPrimaryInstance)
            {
                var notified = _launchRequest.HasPaths
                    ? await _singleInstance.NotifyPrimaryAddAsync(
                        _launchRequest.Paths,
                        TimeSpan.FromSeconds(5))
                    : await _singleInstance.NotifyPrimaryAsync(
                        TimeSpan.FromSeconds(3));
                _log.Info($"第二實例通知主實例；成功={notified}。");
                if (!notified)
                {
                    System.Windows.MessageBox.Show(
                        "無法通知已在執行的 FileBox 主程式。",
                        "FileBox",
                        System.Windows.MessageBoxButton.OK,
                        System.Windows.MessageBoxImage.Error);
                }

                _singleInstance.Dispose();
                _singleInstance = null;
                Shutdown(0);
                return;
            }

            _settings = new SettingsService();
            _ = _settings.Load();
            _startup = new StartupService();
            SynchronizeStartupRegistration();
            ComposeApplication();
            _singleInstance.StartListening();
            if (_launchRequest.HasPaths)
            {
                await AddPathsAndShowAsync(_launchRequest.Paths);
            }

            await CheckStartupRecoveryAsync();
            if (!_launchRequest.HasPaths)
            {
                await PromptForSendToOnceAsync();
            }
        }
        catch (Exception ex)
        {
            _log?.Error("啟動 FileBox", ex);
            ShowFatalDialog(
                "FileBox 無法啟動。請確認應用程式檔案完整，並查看本機記錄檔。");
            Shutdown(-1);
        }
    }

    protected override void OnExit(System.Windows.ExitEventArgs e)
    {
        _exiting = true;

        try
        {
            _hotkey?.Dispose();
            _hotkey = null;
        }
        catch (Exception ex)
        {
            _log?.Error("移除全域熱鍵", ex);
        }

        try
        {
            _settingsWindow?.Close();
            _settingsWindow = null;
        }
        catch (Exception ex)
        {
            _log?.Error("關閉設定視窗", ex);
        }

        try
        {
            if (_shelfWindow is not null)
            {
                _shelfWindow.PrepareForShutdown();
                _shelfWindow.Close();
                _shelfWindow = null;
            }
        }
        catch (Exception ex)
        {
            _log?.Error("關閉暫存架視窗", ex);
        }

        try
        {
            _shelfViewModel?.Dispose();
            _shelfViewModel = null;
        }
        catch (Exception ex)
        {
            _log?.Error("釋放暫存架狀態", ex);
        }

        try
        {
            _tray?.Dispose();
            _tray = null;
        }
        catch (Exception ex)
        {
            _log?.Error("移除托盤圖示", ex);
        }

        try
        {
            _singleInstance?.Dispose();
            _singleInstance = null;
        }
        catch (Exception ex)
        {
            _log?.Error("釋放單一實例資源", ex);
        }

        AppDomain.CurrentDomain.UnhandledException -= OnAppDomainUnhandledException;
        TaskScheduler.UnobservedTaskException -= OnUnobservedTaskException;
        DispatcherUnhandledException -= OnDispatcherUnhandledException;
        base.OnExit(e);
    }

    private void ComposeApplication()
    {
        if (_settings is null || _log is null || _startup is null)
        {
            throw new InvalidOperationException("應用程式服務尚未初始化。");
        }

        _selectionService = new ExplorerSelectionService();
        _destinationResolver = new DestinationResolver(_selectionService);
        var iconService = new ShellItemIconService();
        _store = new StagingStore();
        _journalStore = new TransferJournalStore();
        _recoveryService = new TransferRecoveryService(_journalStore);
        _sendToShortcutService = new SendToShortcutService();
        var transferService = new TransferService(
            new ShellFileTransferOperation(),
            _log,
            _journalStore);

        _shelfViewModel = new ShelfViewModel(
            _store,
            _settings,
            transferService,
            _destinationResolver,
            iconService,
            _log);
        _shelfWindow = new ShelfWindow(_shelfViewModel, _log);
        MainWindow = _shelfWindow;
        _shelfWindow.SettingsRequested += (_, _) => ShowSettingsWindow();
        _shelfWindow.UserInteractionStarted += (_, _) =>
            CaptureDestinationForShelf();
        _shelfWindow.UserInteractionEnded += (_, _) =>
            _destinationResolver?.ClearActivationCapture();
        _shelfWindow.UserActivated += (_, _) =>
            _destinationResolver?.ClearActivationCapture();

        _tray = new TrayService();
        _tray.ShowShelfRequested += (_, _) => ShowShelf();
        _tray.ToggleShelfRequested += (_, _) => ToggleShelf();
        _tray.ClearShelfRequested += async (_, _) => await ClearShelfFromTrayAsync();
        _tray.SettingsRequested += (_, _) => ShowSettingsWindow();
        _tray.InstallSendToRequested += (_, _) => InstallSendToShortcut();
        _tray.RemoveSendToRequested += (_, _) => RemoveSendToShortcut();
        _tray.AutoStartRequested += OnTrayAutoStartRequested;
        _tray.ExitRequested += (_, _) => ShutdownApplication();
        _tray.Initialize();
        _tray.UpdateCount(_store.Count);
        _tray.UpdateAutoStart(_settings.Current.AutoStart);
        _tray.UpdateSendToState(_sendToShortcutService.IsInstalled());

        _store.Changed += OnStoreChanged;

        _hotkey = new HotkeyService();
        _hotkey.ToggleRequested += (_, _) => ToggleShelf();
        if (!_hotkey.Register())
        {
            _log.Info($"全域熱鍵註冊失敗；Win32錯誤={_hotkey.LastWin32Error}。");
            _shelfViewModel.ReportStatus(
                "Ctrl+Alt+Space 已被其他程式使用；仍可從托盤開啟。");
            _tray.ShowNotification(
                "FileBox 熱鍵無法使用",
                "Ctrl+Alt+Space 已被其他程式使用；仍可從托盤開啟。");
        }

        _singleInstance!.ActivationRequested += OnSingleInstanceActivationRequested;
        _singleInstance.AddRequested += OnSingleInstanceAddRequested;
        _settings.Changed += OnSettingsChanged;
    }

    private void ShowShelf()
    {
        if (_exiting || _shelfWindow is null)
        {
            return;
        }

        CaptureDestinationForShelf();
        _shelfWindow.ShowExpanded();
    }

    private void CaptureDestinationForShelf()
    {
        if (_destinationResolver is null || _shelfViewModel is null)
        {
            return;
        }

        var foregroundFolder = _destinationResolver.CaptureForegroundBeforeShelf();
        _shelfViewModel.UpdateExplorerDestination(foregroundFolder);
    }

    private void OnSingleInstanceActivationRequested(object? sender, EventArgs e)
    {
        _log?.Info("收到第二實例顯示要求。");
        _ = Dispatcher.BeginInvoke(
            DispatcherPriority.Normal,
            new Action(ShowShelf));
    }

    private void OnSingleInstanceAddRequested(
        object? sender,
        SingleInstanceAddRequest request)
    {
        _log?.Info("收到第二實例加入路徑要求。");
        _ = Dispatcher.BeginInvoke(
            DispatcherPriority.Send,
            new Action(() => _ = AddPathsAndShowAsync(request.Paths)));
    }

    private async Task AddPathsAndShowAsync(
        IReadOnlyList<string> paths)
    {
        if (_exiting || _shelfViewModel is null || _shelfWindow is null)
        {
            return;
        }

        try
        {
            _ = await _shelfViewModel.AddExternalPathsAsync(paths);
            ShowShelf();
        }
        catch (Exception ex)
        {
            _log?.Error("加入命令列路徑", ex);
            _shelfViewModel.ReportOperationFailure("加入命令列路徑", ex);
            ShowShelf();
        }
    }

    private void ToggleShelf()
    {
        if (_exiting || _shelfWindow is null)
        {
            return;
        }

        if (ShelfInteractionPolicy.ShouldHideOnToggle(
                _shelfWindow.IsVisible,
                _shelfWindow.IsExpanded))
        {
            _destinationResolver?.ClearActivationCapture();
            _shelfWindow.HideShelf();
            return;
        }

        ShowShelf();
    }

    private async Task CheckStartupRecoveryAsync()
    {
        if (_recoveryService is null || _log is null)
        {
            return;
        }

        Models.TransferRecoveryScanResult scan;
        try
        {
            scan = await Task.Run(_recoveryService.Scan);
        }
        catch (Exception ex)
        {
            _log.Error("掃描未完成傳送", ex);
            return;
        }

        if (scan.CleanedJournalCount > 0)
        {
            _log.Info($"已清理 {scan.CleanedJournalCount} 筆無殘留產物的結束 journal。");
        }

        var candidates = scan.Candidates;
        if (_exiting || candidates.Count == 0)
        {
            return;
        }

        try
        {
            await PromptAndRecoverAsync(candidates);
        }
        catch (Exception ex)
        {
            _log.Error("處理未完成傳送", ex);
            _shelfViewModel?.ReportStatus("無法完成未傳送項目的復原提示。");
        }
    }

    private async Task PromptAndRecoverAsync(
        IReadOnlyList<Models.TransferRecoveryCandidate> candidates)
    {
        var recoveryService = _recoveryService;
        if (recoveryService is null)
        {
            return;
        }

        var window = new RecoveryWindow(candidates)
        {
            Owner = _shelfWindow?.IsVisible == true ? _shelfWindow : null
        };
        _ = window.ShowDialog();
        if (window.Choice == RecoveryDialogChoice.Close)
        {
            return;
        }

        if (RecoveryDialogPolicy.ShouldAcknowledgeKeep(window.Choice))
        {
            await Task.Run(() => recoveryService.AcknowledgeKeep(candidates));
            return;
        }

        var restorable = candidates.Where(candidate => candidate.CanRestore).ToArray();
        var keepOnly = candidates.Where(candidate => !candidate.CanRestore).ToArray();
        var results = await Task.Run(
            () => restorable.Select(recoveryService.Restore).ToArray());
        if (keepOnly.Length > 0)
        {
            await Task.Run(() => recoveryService.AcknowledgeKeep(keepOnly));
        }

        var failures = results.Where(result => !result.Restored).ToArray();
        var failedPaths = results
            .Where(result => result.FailedOutputPath is not null)
            .Select(result => result.FailedOutputPath!)
            .ToArray();
        var warnings = results
            .Where(result => result.Restored && !string.IsNullOrWhiteSpace(result.Error))
            .Select(result => result.Error!)
            .ToArray();
        var message = failures.Length == 0
            ? $"已還原 {results.Count(result => result.Restored)} 筆備份。"
            : $"已還原 {results.Count(result => result.Restored)} 筆，另有 {failures.Length} 筆失敗；journal 已保留，下次啟動可再次處理。";
        if (failedPaths.Length > 0)
        {
            message += $"{Environment.NewLine}目前目的地內容另存於：{string.Join(Environment.NewLine, failedPaths)}";
        }
        if (warnings.Length > 0)
        {
            message += $"{Environment.NewLine}{string.Join(Environment.NewLine, warnings)}";
        }

        System.Windows.MessageBox.Show(
            _shelfWindow,
            message,
            "FileBox 復原結果",
            System.Windows.MessageBoxButton.OK,
            failures.Length == 0
                ? System.Windows.MessageBoxImage.Information
                : System.Windows.MessageBoxImage.Warning);
    }

    private async Task ClearShelfFromTrayAsync()
    {
        if (_shelfViewModel is null)
        {
            return;
        }

        ShowShelf();
        try
        {
            await _shelfViewModel.ClearAllAsync();
        }
        catch (Exception ex)
        {
            _log?.Error("從托盤清空暫存架", ex);
        }
    }

    private void ShowSettingsWindow()
    {
        if (_exiting || _settings is null || _startup is null)
        {
            return;
        }

        if (_settingsWindow is not null)
        {
            if (_settingsWindow.WindowState == System.Windows.WindowState.Minimized)
            {
                _settingsWindow.WindowState = System.Windows.WindowState.Normal;
            }

            _settingsWindow.Activate();
            return;
        }

        var viewModel = new SettingsViewModel(_settings, _startup);
        var window = new SettingsWindow(viewModel);
        if (_shelfWindow?.IsVisible == true)
        {
            window.Owner = _shelfWindow;
        }

        _settingsWindow = window;
        try
        {
            _ = window.ShowDialog();
            _tray?.UpdateAutoStart(_settings.Current.AutoStart);
        }
        catch (Exception ex)
        {
            _log?.Error("顯示設定視窗", ex);
            ShowFatalDialog("無法開啟設定視窗。");
        }
        finally
        {
            _settingsWindow = null;
        }
    }

    private void InstallSendToShortcut()
    {
        if (_sendToShortcutService is null)
        {
            return;
        }

        try
        {
            _sendToShortcutService.Install();
            _tray?.UpdateSendToState(true);
            _shelfViewModel?.ReportStatus("已安裝「傳送到 FileBox」右鍵選單。");
            _tray?.ShowNotification(
                "FileBox",
                "已安裝「傳送到 FileBox」右鍵選單。");
        }
        catch (Exception ex)
        {
            _log?.Error("安裝 SendTo 捷徑", ex);
            System.Windows.MessageBox.Show(
                "無法安裝「傳送到 FileBox」右鍵選單。請確認 SendTo 資料夾可寫入。",
                "FileBox",
                System.Windows.MessageBoxButton.OK,
                System.Windows.MessageBoxImage.Error);
        }
    }

    private async Task PromptForSendToOnceAsync()
    {
        if (_settings is null ||
            _sendToShortcutService is null ||
            _exiting)
        {
            return;
        }

        var current = _settings.Current;
        var installed = _sendToShortcutService.IsInstalled();
        if (current.SendToPromptShown)
        {
            _tray?.UpdateSendToState(installed);
            return;
        }

        if (!installed)
        {
            var result = System.Windows.MessageBox.Show(
                _shelfWindow?.IsVisible == true ? _shelfWindow : null,
                "要在檔案總管的「傳送到」選單加入 FileBox 嗎？\n\n" +
                "安裝後可選取檔案，按右鍵 → 傳送到 → FileBox。",
                "FileBox 右鍵選單",
                System.Windows.MessageBoxButton.YesNo,
                System.Windows.MessageBoxImage.Question,
                System.Windows.MessageBoxResult.Yes);
            if (result == System.Windows.MessageBoxResult.Yes)
            {
                try
                {
                    _sendToShortcutService.Install();
                    _tray?.UpdateSendToState(true);
                    _shelfViewModel?.ReportStatus(
                        "已安裝「傳送到 FileBox」右鍵選單。");
                }
                catch (Exception ex)
                {
                    _log?.Error("首次安裝 SendTo 捷徑", ex);
                    System.Windows.MessageBox.Show(
                        "無法安裝「傳送到 FileBox」右鍵選單。你稍後可由托盤選單重試。",
                        "FileBox",
                        System.Windows.MessageBoxButton.OK,
                        System.Windows.MessageBoxImage.Error);
                }
            }
        }

        try
        {
            _settings.Update(settings => settings.SendToPromptShown = true);
        }
        catch (Exception ex)
        {
            _log?.Error("儲存 SendTo 首次提示狀態", ex);
        }

        _tray?.UpdateSendToState(_sendToShortcutService.IsInstalled());
    }

    private void RemoveSendToShortcut()
    {
        if (_sendToShortcutService is null)
        {
            return;
        }

        try
        {
            _sendToShortcutService.Remove();
            _tray?.UpdateSendToState(false);
            _shelfViewModel?.ReportStatus("已移除「傳送到 FileBox」右鍵選單。");
            _tray?.ShowNotification(
                "FileBox",
                "已移除「傳送到 FileBox」右鍵選單。");
        }
        catch (Exception ex)
        {
            _log?.Error("移除 SendTo 捷徑", ex);
            System.Windows.MessageBox.Show(
                "無法移除「傳送到 FileBox」右鍵選單。請確認該捷徑未被占用。",
                "FileBox",
                System.Windows.MessageBoxButton.OK,
                System.Windows.MessageBoxImage.Error);
        }
    }

    private void OnTrayAutoStartRequested(object? sender, bool enabled)
    {
        if (_settings is null || _startup is null)
        {
            return;
        }

        var previous = _settings.Current.AutoStart;
        try
        {
            _startup.SetEnabled(enabled);
            _settings.Update(settings => settings.AutoStart = enabled);
            _tray?.UpdateAutoStart(enabled);
        }
        catch (Exception ex)
        {
            _log?.Error("從托盤切換開機啟動", ex);
            try
            {
                _startup.SetEnabled(previous);
            }
            catch (Exception rollbackException)
            {
                _log?.Error("還原開機啟動登錄", rollbackException);
            }

            _tray?.UpdateAutoStart(previous);
            System.Windows.MessageBox.Show(
                "無法變更開機啟動設定。請確認目前帳戶可寫入登錄機碼。",
                "FileBox",
                System.Windows.MessageBoxButton.OK,
                System.Windows.MessageBoxImage.Error);
        }
    }

    private void OnSettingsChanged(object? sender, EventArgs e)
    {
        if (_settings is null)
        {
            return;
        }

        _tray?.UpdateAutoStart(_settings.Current.AutoStart);
    }

    private void OnStoreChanged(object? sender, EventArgs e)
    {
        var count = _store?.Count ?? 0;
        if (!Dispatcher.CheckAccess())
        {
            _ = Dispatcher.BeginInvoke(
                DispatcherPriority.Background,
                new Action(() => _tray?.UpdateCount(count)));
            return;
        }

        _tray?.UpdateCount(count);
    }

    private void SynchronizeStartupRegistration()
    {
        if (_settings is null || _startup is null)
        {
            return;
        }

        var desired = _settings.Current.AutoStart;
        try
        {
            if (desired && !_startup.IsEnabled())
            {
                _startup.SetEnabled(true);
            }
            else if (!desired && _startup.HasRegistration())
            {
                _startup.SetEnabled(false);
            }
        }
        catch (Exception ex)
        {
            _log?.Error("同步開機啟動設定", ex);
            _shelfViewModel?.ReportStatus("無法同步開機啟動設定。");
        }
    }

    private void ShutdownApplication()
    {
        if (_exiting)
        {
            return;
        }

        if (_shelfViewModel?.IsBusy == true)
        {
            ShowShelf();
            System.Windows.MessageBox.Show(
                _shelfWindow,
                "目前正在傳送檔案。請等待完成，或先按「取消」再退出 FileBox。",
                "無法立即退出",
                System.Windows.MessageBoxButton.OK,
                System.Windows.MessageBoxImage.Information);
            return;
        }

        _exiting = true;
        Shutdown();
    }

    private void RegisterExceptionHandlers()
    {
        DispatcherUnhandledException += OnDispatcherUnhandledException;
        AppDomain.CurrentDomain.UnhandledException += OnAppDomainUnhandledException;
        TaskScheduler.UnobservedTaskException += OnUnobservedTaskException;
    }

    private void OnDispatcherUnhandledException(
        object sender,
        DispatcherUnhandledExceptionEventArgs e)
    {
        _log?.Error("未處理的介面例外", e.Exception);
        e.Handled = true;
        ShowFatalDialog(
            "FileBox 發生未預期的錯誤。目前資料未進行額外刪除，請先檢查暫存架後再操作。");
    }

    private void OnAppDomainUnhandledException(object sender, UnhandledExceptionEventArgs e)
    {
        if (e.ExceptionObject is Exception exception)
        {
            _log?.Error("未處理的背景例外", exception);
            if (!Dispatcher.HasShutdownStarted)
            {
                try
                {
                    Dispatcher.Invoke(
                        new Action(() => ShowFatalDialog(
                            "FileBox 發生致命的背景錯誤，程序可能結束。未完成的傳送會在下次啟動時提供復原提示。")),
                        DispatcherPriority.Send);
                }
                catch (Exception dispatcherException)
                {
                    _log?.Error("顯示背景例外提示", dispatcherException);
                }
            }
        }
    }

    private void OnUnobservedTaskException(
        object? sender,
        UnobservedTaskExceptionEventArgs e)
    {
        _log?.Error("未觀察的工作例外", e.Exception);
        e.SetObserved();
    }

    private void ShowFatalDialog(string message)
    {
        if (_exiting || Interlocked.Exchange(ref _fatalDialogShown, 1) != 0)
        {
            return;
        }

        System.Windows.MessageBox.Show(
            message,
            "FileBox",
            System.Windows.MessageBoxButton.OK,
            System.Windows.MessageBoxImage.Error);
    }
}
