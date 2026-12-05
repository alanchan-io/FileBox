using System.Collections.ObjectModel;
using System.Windows.Threading;
using FileBox.Models;
using FileBox.Services;

namespace FileBox.ViewModels;

public sealed class ShelfViewModel : ObservableObject, IDisposable
{
    private readonly IStagingStore _store;
    private readonly ISettingsService _settings;
    private readonly ITransferService _transferService;
    private readonly IDestinationResolver _destinationResolver;
    private readonly ILogService _log;
    private readonly IItemIconService _iconService;
    private readonly IExplorerLauncher _explorerLauncher;
    private readonly HashSet<string> _selectedPaths = new(StringComparer.OrdinalIgnoreCase);
    private TransferMode _mode;
    private string _statusText = "拖入檔案，或由「傳送到 FileBox」加入";
    private string? _destinationFolder;
    private DestinationSelectionState _destinationState;
    private string _destinationError = string.Empty;
    private string? _lastSuccessfulDestination;
    private bool _lastSuccessfulDestinationAvailable;
    private bool _isBusy;
    private bool _isDropHighlighted;
    private double _progressValue;
    private string _progressText = string.Empty;
    private CancellationTokenSource? _transferCancellation;
    private bool _disposed;

    public ShelfViewModel(
        IStagingStore store,
        ISettingsService settings,
        ITransferService transferService,
        IDestinationResolver destinationResolver,
        IItemIconService iconService,
        ILogService log,
        IExplorerLauncher? explorerLauncher = null)
    {
        _store = store;
        _settings = settings;
        _transferService = transferService;
        _destinationResolver = destinationResolver;
        _iconService = iconService;
        _log = log;
        _explorerLauncher = explorerLauncher ?? new ExplorerLauncher();
        _mode = settings.Current.DefaultMode;

        RemoveCommand = new RelayCommand<ShelfItemViewModel>(
            RemoveItem,
            _ => !IsBusy);
        ClearCommand = new AsyncRelayCommand(
            ClearAsync,
            () => _store.Count > 0 && !IsBusy,
            "清空暫存架",
            exception => HandleCommandException("清空暫存架", exception));
        ShowLocationCommand = new AsyncRelayCommand<ShelfItemViewModel>(
            item => item.ShowInExplorerAsync(),
            _ => !IsBusy,
            "開啟檔案位置",
            exception => HandleCommandException("開啟檔案位置", exception));
        ChooseDestinationCommand = new RelayCommand(
            ChooseDestination,
            () => !IsBusy);
        FollowCurrentDestinationCommand = new RelayCommand(
            FollowCurrentDestination,
            () => !IsBusy);
        OpenDestinationCommand = new AsyncRelayCommand(
            OpenDestinationAsync,
            () => CanOpenDestination,
            "開啟目的地",
            exception => HandleCommandException("開啟目的地", exception));
        SendCommand = new AsyncRelayCommand(
            SendAsync,
            () => _store.Count > 0 && !IsBusy,
            "傳送暫存項目",
            exception => HandleCommandException("傳送暫存項目", exception));
        CancelCommand = new RelayCommand(
            CancelTransfer,
            () => IsBusy);
        SettingsCommand = new RelayCommand(
            () => SettingsRequested?.Invoke(this, EventArgs.Empty));

        _store.Changed += OnStoreChanged;
        _settings.Changed += OnSettingsChanged;
        SyncItems();
    }

    public ObservableCollection<ShelfItemViewModel> Items { get; } = [];

    public ObservableCollection<TransferResultViewModel> LastResults { get; } = [];

    public RelayCommand<ShelfItemViewModel> RemoveCommand { get; }

    public AsyncRelayCommand ClearCommand { get; }

    public AsyncRelayCommand<ShelfItemViewModel> ShowLocationCommand { get; }

    public RelayCommand ChooseDestinationCommand { get; }

    public RelayCommand FollowCurrentDestinationCommand { get; }

    public AsyncRelayCommand OpenDestinationCommand { get; }

    public AsyncRelayCommand SendCommand { get; }

    public RelayCommand CancelCommand { get; }

    public RelayCommand SettingsCommand { get; }

    public Func<Task<bool>>? ConfirmClear { get; set; }

    public Func<TransferConflict, Task<TransferConflictDecision>>? ResolveConflict { get; set; }

    public event EventHandler? SettingsRequested;

    public TransferMode Mode => _mode;

    public bool IsCopyMode
    {
        get => Mode == TransferMode.Copy;
        set
        {
            if (value)
            {
                SetMode(TransferMode.Copy);
            }
        }
    }

    public bool IsMoveMode
    {
        get => Mode == TransferMode.Move;
        set
        {
            if (value)
            {
                SetMode(TransferMode.Move);
            }
        }
    }

    public string ItemCountText => _store.Count == 0
        ? "暫存架是空的"
        : $"{_store.Count} 個項目";

    public string CountBadge => _store.Count.ToString();

    public bool HasItems => _store.Count > 0;

    public bool IsEmpty => !HasItems;

    public bool HasResults => LastResults.Count > 0;

    public bool HasErrors => LastResults.Any(result => result.IsFailure);

    public string StatusText
    {
        get => _statusText;
        private set => SetProperty(ref _statusText, value);
    }

    public DestinationSelectionState DestinationState => _destinationState;

    public string DestinationText => _destinationState switch
    {
        DestinationSelectionState.ManualOnce when
            !string.IsNullOrWhiteSpace(_destinationFolder) =>
            $"送到：本次：{_destinationFolder}",
        DestinationSelectionState.Locked when
            !string.IsNullOrWhiteSpace(_destinationFolder) =>
            $"送到：已鎖定：{_destinationFolder}",
        _ => "送到：自動偵測目前資料夾"
    };

    public string DestinationError => _destinationError;

    public bool HasDestinationError =>
        !string.IsNullOrWhiteSpace(_destinationError);

    public bool IsDestinationLocked
    {
        get => _destinationState == DestinationSelectionState.Locked;
        set
        {
            if (value)
            {
                if (_destinationState == DestinationSelectionState.Auto)
                {
                    OnPropertyChanged(nameof(IsDestinationLocked));
                    return;
                }

                if (string.IsNullOrWhiteSpace(_destinationFolder))
                {
                    SetDestinationError("尚未選擇可鎖定的資料夾。");
                    OnPropertyChanged(nameof(IsDestinationLocked));
                    return;
                }

                SetDestinationSelection(
                    DestinationSelectionState.Locked,
                    _destinationFolder);
                StatusText = "目的地已保持鎖定";
            }
            else if (_destinationState == DestinationSelectionState.Locked)
            {
                SetDestinationSelection(
                    DestinationSelectionState.ManualOnce,
                    _destinationFolder);
                StatusText = "目的地改為本次有效";
            }
        }
    }

    public bool CanLockDestination =>
        !IsBusy &&
        _destinationState != DestinationSelectionState.Auto;

    public string? LastSuccessfulDestination => _lastSuccessfulDestination;

    public bool CanOpenDestination =>
        !IsBusy &&
        _lastSuccessfulDestinationAvailable &&
        !string.IsNullOrWhiteSpace(_lastSuccessfulDestination);

    public string ModeDescription => Mode == TransferMode.Copy
        ? "目前模式：複製"
        : "目前模式：移動";

    public bool IsBusy
    {
        get => _isBusy;
        private set
        {
            if (SetProperty(ref _isBusy, value))
            {
                OnPropertyChanged(nameof(CanInteract));
                OnPropertyChanged(nameof(CanLockDestination));
                OnPropertyChanged(nameof(CanOpenDestination));
                NotifyCommandStates();
            }
        }
    }

    public bool CanInteract => !IsBusy;

    public bool IsDropHighlighted
    {
        get => _isDropHighlighted;
        set => SetProperty(ref _isDropHighlighted, value);
    }

    public double ProgressValue
    {
        get => _progressValue;
        private set => SetProperty(ref _progressValue, value);
    }

    public string ProgressText
    {
        get => _progressText;
        private set => SetProperty(ref _progressText, value);
    }

    public void SetSelectedPaths(IEnumerable<string> paths)
    {
        _selectedPaths.Clear();
        foreach (var path in paths)
        {
            _selectedPaths.Add(path);
        }
    }

    public void AddDroppedPaths(IEnumerable<string> paths)
    {
        ApplyAddResult(_store.AddPaths(paths), "已暫存");
    }

    public async Task<StagingAddResult> AddDroppedPathsAsync(
        IEnumerable<string> paths,
        CancellationToken cancellationToken = default)
    {
        var result = await _store.AddPathsAsync(paths, cancellationToken);
        ApplyAddResult(result, "已暫存");
        return result;
    }

    public async Task<StagingAddResult> AddExternalPathsAsync(
        IEnumerable<string> paths,
        CancellationToken cancellationToken = default)
    {
        var result = await _store.AddPathsAsync(paths, cancellationToken);
        ApplyAddResult(result, "已加入");
        return result;
    }

    public IReadOnlyList<ShelfItem> GetItemsForDrag(IEnumerable<string> paths)
    {
        var requested = new HashSet<string>(paths, StringComparer.OrdinalIgnoreCase);
        return _store.Items
            .Where(item => requested.Contains(item.FullPath))
            .ToArray();
    }

    public async Task ClearAllAsync()
    {
        if (_store.Count == 0 || IsBusy)
        {
            return;
        }

        if (ConfirmClear is not null && !await ConfirmClear())
        {
            return;
        }

        _store.Clear();
        LastResults.Clear();
        SetLastSuccessfulDestination(null, available: false);
        NotifyResultsChanged();
        StatusText = "暫存架已清空";
    }

    public void UpdateExplorerDestination(string? folder)
    {
        if (_destinationState != DestinationSelectionState.Auto)
        {
            return;
        }

        _destinationFolder = string.IsNullOrWhiteSpace(folder) ? null : folder;
        SetDestinationError(string.Empty);
        OnPropertyChanged(nameof(DestinationText));
    }

    public void RefreshMissingStates()
    {
        _store.UpdateMissingStates();
    }

    public async Task RefreshMissingStatesAsync(
        CancellationToken cancellationToken = default)
    {
        if (_disposed)
        {
            return;
        }

        try
        {
            await _store.UpdateMissingStatesAsync(cancellationToken);
        }
        catch (OperationCanceledException)
        {
            return;
        }
        catch (Exception ex)
        {
            _log.Error("重新檢查來源狀態", ex);
        }

        try
        {
            await RefreshLastSuccessfulDestinationAvailabilityAsync(
                cancellationToken);
        }
        catch (OperationCanceledException)
        {
        }
        catch (Exception ex)
        {
            _log.Error("重新檢查開啟目的地狀態", ex);
        }
    }

    public void ReportStatus(string message)
    {
        StatusText = message;
    }

    public void ReportOperationFailure(string operationName, Exception exception)
    {
        HandleCommandException(operationName, exception);
    }

    public void Dispose()
    {
        if (_disposed)
        {
            return;
        }

        _disposed = true;
        _store.Changed -= OnStoreChanged;
        _settings.Changed -= OnSettingsChanged;
        _transferCancellation?.Cancel();
        _transferCancellation?.Dispose();
    }

    private void OnStoreChanged(object? sender, EventArgs e)
    {
        var dispatcher = System.Windows.Application.Current?.Dispatcher;
        if (dispatcher is not null && !dispatcher.CheckAccess())
        {
            _ = dispatcher.InvokeAsync(SyncItems);
            return;
        }

        SyncItems();
    }

    private void SyncItems()
    {
        var sourceItems = _store.Items;
        var sourcePaths = new HashSet<string>(
            sourceItems.Select(item => item.FullPath),
            StringComparer.OrdinalIgnoreCase);

        for (var index = Items.Count - 1; index >= 0; index--)
        {
            if (!sourcePaths.Contains(Items[index].FullPath))
            {
                _selectedPaths.Remove(Items[index].FullPath);
                Items.RemoveAt(index);
            }
        }

        var byPath = Items.ToDictionary(
            item => item.FullPath,
            StringComparer.OrdinalIgnoreCase);
        for (var targetIndex = 0; targetIndex < sourceItems.Count; targetIndex++)
        {
            var source = sourceItems[targetIndex];
            if (!byPath.TryGetValue(source.FullPath, out var item))
            {
                item = new ShelfItemViewModel(source, _iconService);
                Items.Insert(targetIndex, item);
                byPath[source.FullPath] = item;
                _ = item.LoadMetadataAsync();
            }
            else
            {
                item.SyncItem(source);
                var currentIndex = Items.IndexOf(item);
                if (currentIndex != targetIndex)
                {
                    Items.Move(currentIndex, targetIndex);
                }
            }
        }

        if (!HasItems)
        {
            StatusText = "拖入檔案，或由「傳送到 FileBox」加入";
        }

        OnPropertyChanged(nameof(ItemCountText));
        OnPropertyChanged(nameof(CountBadge));
        OnPropertyChanged(nameof(HasItems));
        OnPropertyChanged(nameof(IsEmpty));
        NotifyCommandStates();
    }

    private void RemoveItem(ShelfItemViewModel item)
    {
        if (IsBusy)
        {
            return;
        }

        if (_store.Remove(item.FullPath))
        {
            StatusText = $"已移除「{item.DisplayName}」";
        }
    }

    private async Task ClearAsync()
    {
        await ClearAllAsync();
    }

    private void ChooseDestination()
    {
        if (IsBusy)
        {
            return;
        }

        var selected = _destinationResolver.ChooseFolder(_destinationFolder);
        if (selected is null)
        {
            StatusText = "已取消選擇資料夾";
            return;
        }

        SetDestinationSelection(
            DestinationSelectionState.ManualOnce,
            selected);
        StatusText = "已選擇本次目的地資料夾";
    }

    private void FollowCurrentDestination()
    {
        if (IsBusy)
        {
            return;
        }

        SetDestinationSelection(
            DestinationSelectionState.Auto,
            folder: null);
        StatusText = "目的地已改為跟隨目前資料夾";
    }

    internal async Task OpenDestinationAsync()
    {
        var destination = _lastSuccessfulDestination;
        if (string.IsNullOrWhiteSpace(destination))
        {
            StatusText = "最近一次傳送沒有成功項目，無法開啟目的地。";
            SetLastSuccessfulDestination(destination, available: false);
            return;
        }

        var exists = await IsExistingDirectoryAsync(destination);
        if (!exists)
        {
            SetLastSuccessfulDestination(destination, available: false);
            StatusText = "上次傳送的目的地已不存在或目前無法存取。";
            return;
        }

        SetLastSuccessfulDestination(destination, available: true);
        try
        {
            _explorerLauncher.OpenFolder(destination);
            StatusText = "已開啟上次傳送的目的地";
        }
        catch (Exception ex)
        {
            _log.Error("開啟傳送目的地", ex);
            StatusText = "無法開啟上次傳送的目的地。";
        }
    }

    internal async Task SendAsync()
    {
        if (IsBusy || _store.Count == 0)
        {
            return;
        }

        var selectedItems = _store.Items
            .Where(item => _selectedPaths.Contains(item.FullPath))
            .ToArray();
        var items = selectedItems.Length > 0 ? selectedItems : _store.Items.ToArray();

        var destinationSelection = _destinationState;
        string? destination;
        try
        {
            if (destinationSelection == DestinationSelectionState.Auto)
            {
                destination = _destinationResolver.ResolveDestination();
            }
            else
            {
                var selectedFolder = _destinationFolder;
                if (string.IsNullOrWhiteSpace(selectedFolder) ||
                    !await IsExistingDirectoryAsync(selectedFolder))
                {
                    const string message =
                        "目的地資料夾不存在或目前無法存取，請重新選擇。";
                    SetDestinationError(message);
                    StatusText = message;
                    return;
                }

                destination = Path.GetFullPath(selectedFolder);
            }
        }
        catch (Exception ex)
        {
            _log.Error("選擇傳送目的地", ex);
            StatusText = "無法取得目的地資料夾。";
            return;
        }
        finally
        {
            _destinationResolver.ClearActivationCapture();
        }

        if (string.IsNullOrWhiteSpace(destination))
        {
            StatusText = "已取消傳送";
            return;
        }

        _destinationFolder = destination;
        SetDestinationError(string.Empty);
        OnPropertyChanged(nameof(DestinationText));
        SetLastSuccessfulDestination(null, available: false);

        var transferMode = Mode;
        var keepAfterCopy = _settings.Current.KeepAfterCopy;
        IsBusy = true;
        ProgressValue = 0;
        ProgressText = "準備傳送…";
        LastResults.Clear();
        NotifyResultsChanged();
        foreach (var item in Items)
        {
            item.SetStatus(null);
        }

        _transferCancellation?.Dispose();
        _transferCancellation = new CancellationTokenSource();

        try
        {
            var progress = new Progress<TransferProgress>(OnTransferProgress);
            var result = await _transferService.TransferAsync(
                items,
                destination,
                transferMode,
                ResolveConflict,
                progress,
                _transferCancellation.Token);

            ApplyTransferResults(
                result,
                items,
                transferMode,
                keepAfterCopy,
                destination,
                destinationSelection);
        }
        catch (Exception ex)
        {
            _log.Error("傳送暫存項目", ex);
            StatusText = "傳送失敗；項目已保留在暫存架。";
        }
        finally
        {
            IsBusy = false;
            ProgressText = string.Empty;
            _transferCancellation.Dispose();
            _transferCancellation = null;
            await RefreshMissingStatesAsync();
        }
    }

    private void SetDestinationSelection(
        DestinationSelectionState state,
        string? folder)
    {
        _destinationState = state;
        _destinationFolder = state == DestinationSelectionState.Auto
            ? null
            : folder;
        SetDestinationError(string.Empty);
        OnPropertyChanged(nameof(DestinationState));
        OnPropertyChanged(nameof(DestinationText));
        OnPropertyChanged(nameof(IsDestinationLocked));
        OnPropertyChanged(nameof(CanLockDestination));
        NotifyCommandStates();
    }

    private void SetDestinationError(string message)
    {
        var normalized = message ?? string.Empty;
        if (string.Equals(
                _destinationError,
                normalized,
                StringComparison.Ordinal))
        {
            return;
        }

        _destinationError = normalized;
        OnPropertyChanged(nameof(DestinationError));
        OnPropertyChanged(nameof(HasDestinationError));
    }

    private void SetLastSuccessfulDestination(
        string? destination,
        bool available)
    {
        _lastSuccessfulDestination = destination;
        _lastSuccessfulDestinationAvailable =
            !string.IsNullOrWhiteSpace(destination) && available;
        OnPropertyChanged(nameof(LastSuccessfulDestination));
        OnPropertyChanged(nameof(CanOpenDestination));
        OpenDestinationCommand.NotifyCanExecuteChanged();
    }

    private async Task RefreshLastSuccessfulDestinationAvailabilityAsync(
        CancellationToken cancellationToken)
    {
        var destination = _lastSuccessfulDestination;
        if (string.IsNullOrWhiteSpace(destination))
        {
            SetLastSuccessfulDestination(null, available: false);
            return;
        }

        var available = await IsExistingDirectoryAsync(
            destination,
            cancellationToken);
        if (string.Equals(
                destination,
                _lastSuccessfulDestination,
                StringComparison.OrdinalIgnoreCase))
        {
            SetLastSuccessfulDestination(destination, available);
        }
    }

    private static Task<bool> IsExistingDirectoryAsync(
        string path,
        CancellationToken cancellationToken = default)
    {
        return Task.Run(
            () =>
            {
                cancellationToken.ThrowIfCancellationRequested();
                try
                {
                    return Directory.Exists(Path.GetFullPath(path));
                }
                catch (Exception ex) when (
                    ex is ArgumentException or NotSupportedException or
                    PathTooLongException or UnauthorizedAccessException or
                    IOException or System.Security.SecurityException)
                {
                    return false;
                }
            },
            cancellationToken);
    }

    private void OnTransferProgress(TransferProgress progress)
    {
        ProgressValue = progress.TotalCount == 0
            ? 0
            : progress.CompletedCount * 100d / progress.TotalCount;
        ProgressText = string.IsNullOrWhiteSpace(progress.DisplayName)
            ? progress.Status
            : $"{progress.Status} {progress.DisplayName}（{progress.CompletedCount}/{progress.TotalCount}）";
    }

    private void ApplyTransferResults(
        TransferBatchResult result,
        IReadOnlyList<ShelfItem> requestedItems,
        TransferMode transferMode,
        bool keepAfterCopy,
        string destination,
        DestinationSelectionState destinationSelection)
    {
        var resultsByPath = result.Results.ToDictionary(
            transferResult => transferResult.Item.FullPath,
            StringComparer.OrdinalIgnoreCase);

        foreach (var resultItem in result.Results)
        {
            LastResults.Add(new TransferResultViewModel(resultItem, transferMode));
            var displayItem = Items.FirstOrDefault(
                item => string.Equals(
                    item.FullPath,
                    resultItem.Item.FullPath,
                    StringComparison.OrdinalIgnoreCase));
            if (displayItem is null)
            {
                continue;
            }

            if (resultItem.Success)
            {
                displayItem.SetStatus(
                    transferMode == TransferMode.Copy ? "已複製" : "已移動");
            }
            else if (resultItem.Skipped)
            {
                displayItem.SetStatus(resultItem.Error ?? "已略過");
            }
            else
            {
                displayItem.SetStatus(resultItem.Error ?? "失敗", isError: true);
            }
        }

        foreach (var requestedItem in requestedItems)
        {
            if (!resultsByPath.ContainsKey(requestedItem.FullPath))
            {
                var displayItem = Items.FirstOrDefault(
                    item => string.Equals(
                        item.FullPath,
                        requestedItem.FullPath,
                        StringComparison.OrdinalIgnoreCase));
                displayItem?.SetStatus("未處理", isError: true);
            }
        }

        foreach (var successful in result.Results.Where(r => r.Success))
        {
            if (transferMode == TransferMode.Move || !keepAfterCopy)
            {
                _store.Remove(successful.Item.FullPath);
            }
        }

        if (result.SuccessCount > 0)
        {
            SetLastSuccessfulDestination(destination, available: true);
            if (destinationSelection == DestinationSelectionState.ManualOnce &&
                !result.WasCanceled)
            {
                SetDestinationSelection(
                    DestinationSelectionState.Auto,
                    folder: null);
            }
        }

        var parts = new List<string>();
        if (result.SuccessCount > 0)
        {
            parts.Add(transferMode == TransferMode.Copy
                ? $"已複製 {result.SuccessCount} 個"
                : $"已移動 {result.SuccessCount} 個");
        }

        if (result.FailureCount > 0)
        {
            parts.Add($"失敗 {result.FailureCount} 個");
        }

        if (result.SkippedCount > 0)
        {
            parts.Add($"略過 {result.SkippedCount} 個");
        }

        if (result.WasCanceled)
        {
            parts.Add("操作已取消");
        }

        if (parts.Count == 0)
        {
            parts.Add("沒有項目被處理");
        }

        StatusText = string.Join("、", parts);
        NotifyResultsChanged();
    }

    private void CancelTransfer()
    {
        _transferCancellation?.Cancel();
        ProgressText = "正在取消；目前項目完成後停止後續項目…";
        StatusText = "已要求取消傳送";
    }

    private void SetMode(TransferMode mode)
    {
        if (_mode == mode)
        {
            return;
        }

        _mode = mode;
        OnPropertyChanged(nameof(Mode));
        OnPropertyChanged(nameof(IsCopyMode));
        OnPropertyChanged(nameof(IsMoveMode));
        OnPropertyChanged(nameof(ModeDescription));

        try
        {
            _settings.Update(settings => settings.DefaultMode = mode);
        }
        catch (Exception ex)
        {
            _log.Error("儲存傳送模式", ex);
            StatusText = "無法儲存模式設定。";
        }
    }

    private void OnSettingsChanged(object? sender, EventArgs e)
    {
        var mode = _settings.Current.DefaultMode;
        if (_mode == mode)
        {
            return;
        }

        _mode = mode;
        OnPropertyChanged(nameof(Mode));
        OnPropertyChanged(nameof(IsCopyMode));
        OnPropertyChanged(nameof(IsMoveMode));
        OnPropertyChanged(nameof(ModeDescription));
    }

    private void NotifyCommandStates()
    {
        RemoveCommand.NotifyCanExecuteChanged();
        ClearCommand.NotifyCanExecuteChanged();
        ShowLocationCommand.NotifyCanExecuteChanged();
        ChooseDestinationCommand.NotifyCanExecuteChanged();
        FollowCurrentDestinationCommand.NotifyCanExecuteChanged();
        OpenDestinationCommand.NotifyCanExecuteChanged();
        SendCommand.NotifyCanExecuteChanged();
        CancelCommand.NotifyCanExecuteChanged();
    }

    private void NotifyResultsChanged()
    {
        OnPropertyChanged(nameof(HasResults));
        OnPropertyChanged(nameof(HasErrors));
    }

    private void HandleCommandException(string operationName, Exception exception)
    {
        _log.Error(operationName, exception);
        StatusText = $"{operationName}失敗；詳細原因已寫入本機記錄。";
    }

    private void ApplyAddResult(
        StagingAddResult result,
        string addedLabel)
    {
        var messages = new List<string>();

        if (result.AddedCount > 0)
        {
            messages.Add($"{addedLabel} {result.AddedCount} 個項目");
        }

        if (result.DuplicateCount > 0)
        {
            messages.Add($"略過 {result.DuplicateCount} 個重複項目");
        }

        if (result.InvalidCount > 0)
        {
            messages.Add($"略過 {result.InvalidCount} 個無效項目");
        }

        if (result.CapacityRejectedCount > 0)
        {
            messages.Add($"已達 50 項上限，略過 {result.CapacityRejectedCount} 項");
        }

        StatusText = messages.Count == 0
            ? "沒有可暫存的項目"
            : string.Join("；", messages);
        NotifyCommandStates();
    }
}
