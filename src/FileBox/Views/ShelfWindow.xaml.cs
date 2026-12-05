using System.ComponentModel;
using System.Diagnostics;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Controls.Primitives;
using System.Windows.Input;
using System.Windows.Interop;
using System.Windows.Media;
using System.Windows.Media.Animation;
using System.Windows.Threading;
using FileBox.Interop;
using FileBox.Models;
using FileBox.Services;
using FileBox.ViewModels;
using Microsoft.Win32;

namespace FileBox.Views;

public partial class ShelfWindow : Window
{
    private const double CollapsedWidth = 44;
    private const double CollapsedHeight = 104;
    private const double ExpandedWidth = 402;
    private const double MaximumExpandedHeight = 520;

    private readonly ShelfViewModel _viewModel;
    private readonly ILogService? _log;
    private readonly DispatcherTimer _collapseTimer;
    private HwndSource? _windowSource;
    private System.Windows.Point _dragStartPoint;
    private ShelfItemViewModel? _dragCandidate;
    private bool _isExpanded;
    private bool _allowClose;
    private bool _isAnimating;
    private bool _displaySettingsSubscribed;
    private int _animationGeneration;
    private bool _hasMouseEntered;
    private bool _hasBeenActivated;
    private bool _captureRequestedForPointerSequence;

    public ShelfWindow(
        ShelfViewModel viewModel,
        ILogService? log = null)
    {
        InitializeComponent();
        _viewModel = viewModel;
        _log = log;
        DataContext = viewModel;

        _collapseTimer = new DispatcherTimer(DispatcherPriority.Background)
        {
            Interval = TimeSpan.FromMilliseconds(800)
        };
        _collapseTimer.Tick += OnCollapseTimerTick;

        _viewModel.ConfirmClear = ConfirmClearAsync;
        _viewModel.ResolveConflict = ResolveConflictAsync;
        _viewModel.SettingsRequested += OnSettingsRequested;
        _viewModel.PropertyChanged += OnViewModelPropertyChanged;
    }

    public event EventHandler? SettingsRequested;

    public event EventHandler? UserInteractionStarted;

    public event EventHandler? UserInteractionEnded;

    public event EventHandler? UserActivated;

    public bool IsExpanded => _isExpanded;

    public bool IsActuallyVisible => IsVisible;

    public void ShowExpanded()
    {
        _ = _viewModel.RefreshMissingStatesAsync();
        if (IsVisible && _isExpanded)
        {
            ApplyNoActivateTopmost();
            return;
        }

        _hasMouseEntered = false;
        SetExpanded(true, animate: true);
    }

    public void CollapseShelf()
    {
        SetExpanded(false, animate: true);
    }

    public void ToggleFromHotkey()
    {
        if (IsVisible && _isExpanded)
        {
            HideShelf();
            return;
        }

        ShowExpanded();
    }

    public void HideShelf()
    {
        _collapseTimer.Stop();
        _hasMouseEntered = false;
        if (IsVisible)
        {
            Hide();
        }
    }

    public void PrepareForShutdown()
    {
        _allowClose = true;
        _collapseTimer.Stop();
    }

    private void SetExpanded(bool expanded, bool animate, bool hideAfter = false)
    {
        _isExpanded = expanded;
        DropOverlay.Visibility = _viewModel.IsDropHighlighted
            ? Visibility.Visible
            : Visibility.Collapsed;
        ExpandedPanel.Visibility = expanded ? Visibility.Visible : Visibility.Collapsed;
        CollapsedPanel.Visibility = expanded ? Visibility.Collapsed : Visibility.Visible;

        var desiredWidth = expanded ? ExpandedWidth : CollapsedWidth;
        var desiredHeight = expanded ? CalculateExpandedHeight() : CollapsedHeight;

        if (!IsVisible)
        {
            StopWindowAnimations();
            _ = EnsureWindowHandle();
            var placement = GetPlacement(desiredWidth, desiredHeight);
            Width = desiredWidth;
            Height = desiredHeight;
            Show();
            Width = placement.DipWidth;
            Height = placement.DipHeight;
            ApplyPlacement(placement);
            ApplyNoActivateTopmost();
            if (hideAfter)
            {
                HideShelf();
            }

            return;
        }

        ApplyNoActivateTopmost();
        var targetPlacement = GetPlacement(desiredWidth, desiredHeight);
        if (!animate || !SystemParameters.ClientAreaAnimation)
        {
            StopWindowAnimations();
            Width = targetPlacement.DipWidth;
            Height = targetPlacement.DipHeight;
            ApplyPlacement(targetPlacement);
            if (hideAfter)
            {
                HideShelf();
            }

            return;
        }

        StopWindowAnimations();
        _isAnimating = true;
        var generation = ++_animationGeneration;
        MoveWindowAnchor(targetPlacement);
        var duration = TimeSpan.FromMilliseconds(180);
        var easing = new CubicEase { EasingMode = EasingMode.EaseOut };
        BeginAnimation(
            HeightProperty,
            new DoubleAnimation(ActualHeight, targetPlacement.DipHeight, duration)
            {
                EasingFunction = easing
            });
        var widthAnimation = new DoubleAnimation(
            ActualWidth,
            targetPlacement.DipWidth,
            duration)
        {
            EasingFunction = easing
        };
        widthAnimation.Completed += (_, _) =>
        {
            if (generation != _animationGeneration)
            {
                return;
            }

            _isAnimating = false;
            BeginAnimation(WidthProperty, null);
            BeginAnimation(HeightProperty, null);
            Width = targetPlacement.DipWidth;
            Height = targetPlacement.DipHeight;
            ApplyPlacement(targetPlacement);
            if (hideAfter)
            {
                HideShelf();
            }
        };
        BeginAnimation(WidthProperty, widthAnimation);
    }

    private double CalculateExpandedHeight()
    {
        var extraForResults = _viewModel.HasResults ? 82 : 0;
        var desired = 278 + (_viewModel.Items.Count * 51) + extraForResults;
        return Math.Clamp(desired, 330, MaximumExpandedHeight);
    }

    private ShelfPlacement GetPlacement(double widthDip, double heightDip)
    {
        var handle = EnsureWindowHandle();
        PixelBounds? monitorWorkArea = null;
        uint dpi = 0;
        if (handle != nint.Zero)
        {
            var monitor = NativeMethods.MonitorFromWindow(
                handle,
                NativeMethods.MonitorDefaultToNearest);
            var info = NativeMethods.MonitorInfo.Create();
            if (monitor != nint.Zero &&
                NativeMethods.GetMonitorInfo(monitor, ref info))
            {
                monitorWorkArea = new PixelBounds(
                    info.Work.Left,
                    info.Work.Top,
                    info.Work.Right,
                    info.Work.Bottom);
                dpi = NativeMethods.GetDpiForWindow(handle);
            }
        }

        dpi = dpi == 0
            ? (handle != nint.Zero
                ? NativeMethods.GetDpiForWindow(handle)
                : NativeMethods.GetDpiForSystem())
            : dpi;
        if (dpi == 0)
        {
            dpi = (uint)Math.Round(
                96 * Math.Max(VisualTreeHelper.GetDpi(this).DpiScaleX, 0.1),
                MidpointRounding.AwayFromZero);
        }

        var screen = handle != nint.Zero
            ? System.Windows.Forms.Screen.FromHandle(handle)
            : System.Windows.Forms.Screen.PrimaryScreen;
        var workArea = screen?.WorkingArea ??
                       System.Windows.Forms.SystemInformation.WorkingArea;
        var fallbackWorkArea = new PixelBounds(
            workArea.Left,
            workArea.Top,
            workArea.Right,
            workArea.Bottom);
        var placement = ShelfPlacementCalculator.CalculateWithFallback(
            monitorWorkArea,
            fallbackWorkArea,
            widthDip,
            heightDip,
            dpi);
        var usedWorkArea = monitorWorkArea ?? fallbackWorkArea;
        var source = monitorWorkArea is null
            ? "physical-fallback(monitor-info-unavailable)"
            : "monitor";
        _log?.Info(
            $"暫存架定位；來源={source}；" +
            $"DPI={dpi}；工作區={usedWorkArea.Left},{usedWorkArea.Top}," +
            $"{usedWorkArea.Right},{usedWorkArea.Bottom}；" +
            $"目標={placement.Left},{placement.Top},{placement.Width},{placement.Height}");
        return placement;
    }

    private nint EnsureWindowHandle()
    {
        var helper = new WindowInteropHelper(this);
        if (helper.Handle != nint.Zero)
        {
            return helper.Handle;
        }

        try
        {
            return helper.EnsureHandle();
        }
        catch (InvalidOperationException)
        {
            return nint.Zero;
        }
    }

    private void ApplyPlacement(ShelfPlacement placement)
    {
        var handle = new WindowInteropHelper(this).Handle;
        if (handle == nint.Zero)
        {
            return;
        }

        _ = NativeMethods.SetWindowPos(
            handle,
            NativeMethods.HwndTopmost,
            placement.Left,
            placement.Top,
            placement.Width,
            placement.Height,
            NativeMethods.SwpNoActivate |
            NativeMethods.SwpShowWindow);
    }

    private void MoveWindowAnchor(ShelfPlacement placement)
    {
        var handle = new WindowInteropHelper(this).Handle;
        if (handle == nint.Zero ||
            !NativeMethods.GetWindowRect(handle, out var current))
        {
            return;
        }

        var currentWidth = current.Right - current.Left;
        var currentHeight = current.Bottom - current.Top;
        var x = placement.Width >= currentWidth
            ? placement.Left
            : current.Left;
        var y = placement.Height >= currentHeight
            ? placement.Top
            : current.Top;
        _ = NativeMethods.SetWindowPos(
            handle,
            NativeMethods.HwndTopmost,
            x,
            y,
            0,
            0,
            NativeMethods.SwpNoSize |
            NativeMethods.SwpNoActivate |
            NativeMethods.SwpShowWindow);
    }

    private void StopWindowAnimations()
    {
        _animationGeneration++;
        _isAnimating = false;
        BeginAnimation(WidthProperty, null);
        BeginAnimation(HeightProperty, null);
        BeginAnimation(LeftProperty, null);
        BeginAnimation(TopProperty, null);
    }

    private void RepositionCurrentWindow()
    {
        if (!IsVisible)
        {
            return;
        }

        StopWindowAnimations();
        var width = _isExpanded ? ExpandedWidth : CollapsedWidth;
        var height = _isExpanded ? CalculateExpandedHeight() : CollapsedHeight;
        var placement = GetPlacement(width, height);
        Width = placement.DipWidth;
        Height = placement.DipHeight;
        ApplyPlacement(placement);
        ApplyNoActivateTopmost();
    }

    private void ApplyNoActivateTopmost()
    {
        var handle = new WindowInteropHelper(this).Handle;
        if (handle == nint.Zero)
        {
            return;
        }

        _ = NativeMethods.SetWindowPos(
            handle,
            NativeMethods.HwndTopmost,
            0,
            0,
            0,
            0,
            NativeMethods.SwpNoMove |
            NativeMethods.SwpNoSize |
            NativeMethods.SwpNoActivate |
            NativeMethods.SwpShowWindow);
    }

    private async Task<bool> ConfirmClearAsync()
    {
        await Task.CompletedTask;
        var result = MessageBox.Show(
            this,
            "確定要清空暫存架嗎？原檔案不會被刪除。",
            "清空暫存架",
            MessageBoxButton.OKCancel,
            MessageBoxImage.Question,
            MessageBoxResult.Cancel);
        return result == MessageBoxResult.OK;
    }

    private async Task<TransferConflictDecision> ResolveConflictAsync(
        TransferConflict conflict)
    {
        var dialog = new ConflictWindow(conflict)
        {
            Owner = IsVisible ? this : null
        };
        var result = dialog.ShowDialog();
        await Task.CompletedTask;
        return result == true
            ? dialog.Decision
            : TransferConflictDecision.Cancel;
    }

    private void OnSourceInitialized(object? sender, EventArgs e)
    {
        var handle = new WindowInteropHelper(this).Handle;
        var style = NativeMethods.GetWindowLongPtr(handle, NativeMethods.GwlExStyle).ToInt64();
        style |= NativeMethods.WsExToolWindow;
        style &= ~NativeMethods.WsExAppWindow;
        _ = NativeMethods.SetWindowLongPtr(
            handle,
            NativeMethods.GwlExStyle,
            new nint(style));

        _windowSource = HwndSource.FromHwnd(handle);
        _windowSource?.AddHook(WindowMessageHook);
        if (!_displaySettingsSubscribed)
        {
            SystemEvents.DisplaySettingsChanged += OnDisplaySettingsChanged;
            _displaySettingsSubscribed = true;
        }
    }

    private nint WindowMessageHook(
        nint hwnd,
        int message,
        nint wParam,
        nint lParam,
        ref bool handled)
    {
        if (message == NativeMethods.WmDpiChanged &&
            !Dispatcher.HasShutdownStarted)
        {
            _ = Dispatcher.BeginInvoke(
                DispatcherPriority.Background,
                new Action(RepositionCurrentWindow));
        }

        return nint.Zero;
    }

    private void OnDisplaySettingsChanged(object? sender, EventArgs e)
    {
        if (Dispatcher.HasShutdownStarted)
        {
            return;
        }

        _ = Dispatcher.BeginInvoke(
            DispatcherPriority.Background,
            new Action(RepositionCurrentWindow));
    }

    private void OnWindowMouseEnter(object sender, MouseEventArgs e)
    {
        UserInteractionStarted?.Invoke(this, EventArgs.Empty);
        _collapseTimer.Stop();
        _hasMouseEntered = true;
        if (!_isExpanded && !_isAnimating)
        {
            SetExpanded(true, animate: true);
        }
    }

    private void OnWindowPreviewMouseDown(
        object sender,
        MouseButtonEventArgs e)
    {
        if (!IsActive)
        {
            _captureRequestedForPointerSequence = true;
            UserInteractionStarted?.Invoke(this, EventArgs.Empty);
        }
    }

    private void OnWindowMouseLeave(object sender, MouseEventArgs e)
    {
        UserInteractionEnded?.Invoke(this, EventArgs.Empty);
        if (!_hasMouseEntered ||
            _viewModel.IsBusy ||
            _viewModel.IsDropHighlighted)
        {
            return;
        }

        ScheduleCollapse();
    }

    private void OnCollapseTimerTick(object? sender, EventArgs e)
    {
        _collapseTimer.Stop();
        if (IsMouseOver || _viewModel.IsBusy || _viewModel.IsDropHighlighted)
        {
            return;
        }

        SetExpanded(
            false,
            animate: true,
            hideAfter: !_viewModel.HasItems);
        _hasMouseEntered = false;
    }

    private void OnCollapseClick(object sender, RoutedEventArgs e)
    {
        SetExpanded(false, animate: true);
    }

    private void OnDestinationMenuClick(object sender, RoutedEventArgs e)
    {
        if (sender is not Button { ContextMenu: { } menu } button)
        {
            return;
        }

        menu.DataContext = DataContext;
        menu.PlacementTarget = button;
        menu.Placement = PlacementMode.Bottom;
        menu.IsOpen = true;
        e.Handled = true;
    }

    private void OnWindowKeyDown(object sender, KeyEventArgs e)
    {
        if (e.Key == Key.Escape)
        {
            HideShelf();
            e.Handled = true;
        }
    }

    private void OnDragEnter(object sender, DragEventArgs e)
    {
        UpdateDragState(e);
    }

    private void OnDragOver(object sender, DragEventArgs e)
    {
        UpdateDragState(e);
    }

    private void UpdateDragState(DragEventArgs e)
    {
        if (!e.Data.GetDataPresent(DataFormats.FileDrop))
        {
            e.Effects = DragDropEffects.None;
            e.Handled = true;
            return;
        }

        e.Effects = DragDropEffects.Copy;
        e.Handled = true;
        _hasMouseEntered = true;
        _viewModel.IsDropHighlighted = true;
        DropOverlay.Visibility = Visibility.Visible;
        _collapseTimer.Stop();
        if (!_isExpanded)
        {
            SetExpanded(true, animate: true);
        }
    }

    private void OnDragLeave(object sender, DragEventArgs e)
    {
        _viewModel.IsDropHighlighted = false;
        DropOverlay.Visibility = Visibility.Collapsed;
        var position = e.GetPosition(this);
        var pointerInside = position.X >= 0 &&
                            position.Y >= 0 &&
                            position.X <= ActualWidth &&
                            position.Y <= ActualHeight;
        if (ShelfInteractionPolicy.ShouldCollapseAfterDragLeave(
                _viewModel.HasItems,
                pointerInside) &&
            !_viewModel.IsBusy)
        {
            SetExpanded(
                false,
                animate: true,
                hideAfter: true);
        }
        else if (!pointerInside)
        {
            ScheduleCollapse();
        }

        e.Handled = true;
    }

    private async void OnDrop(object sender, DragEventArgs e)
    {
        _viewModel.IsDropHighlighted = false;
        DropOverlay.Visibility = Visibility.Collapsed;
        if (!e.Data.GetDataPresent(DataFormats.FileDrop))
        {
            e.Effects = DragDropEffects.None;
            e.Handled = true;
            return;
        }

        if (e.Data.GetData(DataFormats.FileDrop) is string[] paths)
        {
            e.Effects = DragDropEffects.Copy;
            e.Handled = true;
            try
            {
                await _viewModel.AddDroppedPathsAsync(paths);
            }
            catch (Exception ex)
            {
                _viewModel.ReportOperationFailure("讀取拖入項目", ex);
            }

            ShowExpanded();
        }
    }

    private void OnSelectionChanged(object sender, SelectionChangedEventArgs e)
    {
        _viewModel.SetSelectedPaths(
            ItemsList.SelectedItems
                .OfType<ShelfItemViewModel>()
                .Select(item => item.FullPath));
    }

    private void OnItemsPreviewMouseLeftButtonDown(
        object sender,
        MouseButtonEventArgs e)
    {
        _dragCandidate = null;
        if (_viewModel.IsBusy || FindAncestor<Button>(e.OriginalSource as DependencyObject) is not null)
        {
            return;
        }

        var container = FindAncestor<ListBoxItem>(e.OriginalSource as DependencyObject);
        if (container?.DataContext is ShelfItemViewModel item)
        {
            _dragCandidate = item;
            _dragStartPoint = e.GetPosition(ItemsList);
        }
    }

    private void OnItemsPreviewMouseMove(object sender, MouseEventArgs e)
    {
        if (e.LeftButton != MouseButtonState.Pressed || _dragCandidate is null)
        {
            return;
        }

        var current = e.GetPosition(ItemsList);
        if (Math.Abs(current.X - _dragStartPoint.X) < SystemParameters.MinimumHorizontalDragDistance &&
            Math.Abs(current.Y - _dragStartPoint.Y) < SystemParameters.MinimumVerticalDragDistance)
        {
            return;
        }

        var selected = ItemsList.SelectedItems
            .OfType<ShelfItemViewModel>()
            .ToArray();
        var paths = selected.Contains(_dragCandidate)
            ? selected.Select(item => item.FullPath).ToArray()
            : [_dragCandidate.FullPath];

        var items = _viewModel.GetItemsForDrag(paths);
        if (items.Count == 0)
        {
            _viewModel.ReportStatus("拖出失敗：找不到可用的來源。");
            _dragCandidate = null;
            return;
        }

        var data = ShelfDragDataFactory.Create(
            items.Select(item => item.FullPath).ToArray(),
            _viewModel.Mode);

        _dragCandidate = null;
        _collapseTimer.Stop();
        try
        {
            var dragResult = DragDrop.DoDragDrop(
                ItemsList,
                data,
                DragDropEffects.Copy | DragDropEffects.Move);
            _viewModel.ReportStatus(
                ShelfInteractionPolicy.IsSuccessfulDrag(dragResult)
                    ? "已拖出；若已在檔案總管移動，可手動清除清單。"
                    : "已取消拖出；項目仍保留在暫存架。");
        }
        catch (Exception)
        {
            _viewModel.ReportStatus("拖出失敗；項目仍保留在暫存架。");
        }
        finally
        {
            _viewModel.SetSelectedPaths(
                ItemsList.SelectedItems
                    .OfType<ShelfItemViewModel>()
                    .Select(item => item.FullPath));
        }
    }

    private void OnItemsDoubleClick(object sender, MouseButtonEventArgs e)
    {
        if (FindAncestor<Button>(e.OriginalSource as DependencyObject) is not null)
        {
            return;
        }

        var container = FindAncestor<ListBoxItem>(e.OriginalSource as DependencyObject);
        if (container?.DataContext is ShelfItemViewModel item)
        {
            _viewModel.ShowLocationCommand.Execute(item);
            e.Handled = true;
        }
    }

    private void OnViewModelPropertyChanged(object? sender, PropertyChangedEventArgs e)
    {
        if (e.PropertyName == nameof(ShelfViewModel.IsBusy) &&
            ShelfInteractionPolicy.ShouldScheduleCollapseAfterBusyChange(
                wasBusy: true,
                isBusy: _viewModel.IsBusy,
                pointerInsideWindow: IsMouseOver,
                isDraggingOver: _viewModel.IsDropHighlighted) &&
            IsVisible &&
            _isExpanded)
        {
            ScheduleCollapse();
        }

        if (!_isExpanded || !IsVisible || _isAnimating)
        {
            return;
        }

        if (e.PropertyName is nameof(ShelfViewModel.HasResults) or
            nameof(ShelfViewModel.HasItems))
        {
            var targetHeight = CalculateExpandedHeight();
            var targetPlacement = GetPlacement(ExpandedWidth, targetHeight);
            if (!SystemParameters.ClientAreaAnimation)
            {
                StopWindowAnimations();
                Height = targetPlacement.DipHeight;
                ApplyPlacement(targetPlacement);
                return;
            }

            StopWindowAnimations();
            _isAnimating = true;
            var generation = ++_animationGeneration;
            MoveWindowAnchor(targetPlacement);
            var duration = TimeSpan.FromMilliseconds(140);
            var animation = new DoubleAnimation(
                ActualHeight,
                targetPlacement.DipHeight,
                duration);
            animation.Completed += (_, _) =>
            {
                if (generation != _animationGeneration)
                {
                    return;
                }

                _isAnimating = false;
                BeginAnimation(HeightProperty, null);
                Height = targetPlacement.DipHeight;
                ApplyPlacement(targetPlacement);
            };
            BeginAnimation(HeightProperty, animation);
        }
    }

    private void OnSettingsRequested(object? sender, EventArgs e)
    {
        SettingsRequested?.Invoke(this, EventArgs.Empty);
    }

    private void OnClosing(object? sender, CancelEventArgs e)
    {
        if (_allowClose)
        {
            return;
        }

        e.Cancel = true;
        HideShelf();
    }

    protected override void OnClosed(EventArgs e)
    {
        if (_displaySettingsSubscribed)
        {
            SystemEvents.DisplaySettingsChanged -= OnDisplaySettingsChanged;
            _displaySettingsSubscribed = false;
        }

        if (_windowSource is not null)
        {
            _windowSource.RemoveHook(WindowMessageHook);
            _windowSource = null;
        }

        base.OnClosed(e);
    }

    protected override void OnActivated(EventArgs e)
    {
        _hasBeenActivated = true;
        if (_captureRequestedForPointerSequence)
        {
            _captureRequestedForPointerSequence = false;
        }
        else
        {
            UserActivated?.Invoke(this, EventArgs.Empty);
        }

        base.OnActivated(e);
    }

    protected override void OnDeactivated(EventArgs e)
    {
        if (_hasBeenActivated)
        {
            UserInteractionEnded?.Invoke(this, EventArgs.Empty);
            _hasBeenActivated = false;
            _captureRequestedForPointerSequence = false;
        }

        base.OnDeactivated(e);
    }

    private void ScheduleCollapse()
    {
        if (!_hasMouseEntered ||
            _viewModel.IsBusy ||
            _viewModel.IsDropHighlighted)
        {
            return;
        }

        _collapseTimer.Stop();
        _collapseTimer.Start();
    }

    private static T? FindAncestor<T>(DependencyObject? current)
        where T : DependencyObject
    {
        while (current is not null)
        {
            if (current is T match)
            {
                return match;
            }

            current = System.Windows.Media.VisualTreeHelper.GetParent(current);
        }

        return null;
    }
}
