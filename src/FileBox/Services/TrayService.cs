using System.Windows;
using System.Windows.Controls;
using H.NotifyIcon;
using H.NotifyIcon.Core;

namespace FileBox.Services;

public sealed class TrayService : ITrayService
{
    private TaskbarIcon? _taskbarIcon;
    private MenuItem? _clearMenuItem;
    private MenuItem? _autoStartMenuItem;
    private MenuItem? _installSendToMenuItem;
    private MenuItem? _removeSendToMenuItem;
    private bool _disposed;

    public event EventHandler? ShowShelfRequested;

    public event EventHandler? ToggleShelfRequested;

    public event EventHandler? ClearShelfRequested;

    public event EventHandler? SettingsRequested;

    public event EventHandler? InstallSendToRequested;

    public event EventHandler? RemoveSendToRequested;

    public event EventHandler<bool>? AutoStartRequested;

    public event EventHandler? ExitRequested;

    public void Initialize()
    {
        if (_taskbarIcon is not null || _disposed)
        {
            return;
        }

        var menu = new ContextMenu();
        var showItem = new MenuItem { Header = "顯示暫存架" };
        showItem.Click += (_, _) => ShowShelfRequested?.Invoke(this, EventArgs.Empty);
        menu.Items.Add(showItem);

        _clearMenuItem = new MenuItem { Header = "清空暫存架", IsEnabled = false };
        _clearMenuItem.Click += (_, _) => ClearShelfRequested?.Invoke(this, EventArgs.Empty);
        menu.Items.Add(_clearMenuItem);

        menu.Items.Add(new Separator());
        var settingsItem = new MenuItem { Header = "設定" };
        settingsItem.Click += (_, _) => SettingsRequested?.Invoke(this, EventArgs.Empty);
        menu.Items.Add(settingsItem);

        _installSendToMenuItem = new MenuItem
        {
            Header = "安裝右鍵選單（傳送到 FileBox）"
        };
        _installSendToMenuItem.Click += (_, _) =>
            InstallSendToRequested?.Invoke(this, EventArgs.Empty);
        menu.Items.Add(_installSendToMenuItem);

        _removeSendToMenuItem = new MenuItem
        {
            Header = "移除右鍵選單"
        };
        _removeSendToMenuItem.Click += (_, _) =>
            RemoveSendToRequested?.Invoke(this, EventArgs.Empty);
        menu.Items.Add(_removeSendToMenuItem);

        _autoStartMenuItem = new MenuItem
        {
            Header = "開機啟動",
            IsCheckable = true
        };
        _autoStartMenuItem.Click += (_, _) =>
        {
            if (_autoStartMenuItem is not null)
            {
                AutoStartRequested?.Invoke(
                    this,
                    _autoStartMenuItem.IsChecked);
            }
        };
        menu.Items.Add(_autoStartMenuItem);

        menu.Items.Add(new Separator());
        var exitItem = new MenuItem { Header = "退出" };
        exitItem.Click += (_, _) => ExitRequested?.Invoke(this, EventArgs.Empty);
        menu.Items.Add(exitItem);

        _taskbarIcon = new TaskbarIcon
        {
            Icon = System.Drawing.SystemIcons.Application,
            ToolTipText = "FileBox 暫存架",
            ContextMenu = menu,
            NoLeftClickDelay = true,
            Visibility = Visibility.Visible
        };
        _taskbarIcon.TrayLeftMouseUp += (_, _) =>
            ToggleShelfRequested?.Invoke(this, EventArgs.Empty);
        _taskbarIcon.ForceCreate();
    }

    public void UpdateCount(int count)
    {
        if (_taskbarIcon is not null)
        {
            _taskbarIcon.ToolTipText = count == 0
                ? "FileBox 暫存架（空）"
                : $"FileBox 暫存架（{count} 個項目）";
        }

        if (_clearMenuItem is not null)
        {
            _clearMenuItem.IsEnabled = count > 0;
        }
    }

    public void UpdateAutoStart(bool enabled)
    {
        if (_autoStartMenuItem is not null)
        {
            _autoStartMenuItem.IsChecked = enabled;
        }
    }

    public void UpdateSendToState(bool installed)
    {
        if (_installSendToMenuItem is not null)
        {
            _installSendToMenuItem.IsEnabled = !installed;
        }

        if (_removeSendToMenuItem is not null)
        {
            _removeSendToMenuItem.IsEnabled = installed;
        }
    }

    public void ShowNotification(string title, string message)
    {
        try
        {
            _taskbarIcon?.ShowNotification(
                title,
                message,
                NotificationIcon.Warning);
        }
        catch (Exception)
        {
            // A notification failure must not affect tray availability.
        }
    }

    public void Dispose()
    {
        if (_disposed)
        {
            return;
        }

        _disposed = true;
        _taskbarIcon?.Dispose();
        _taskbarIcon = null;
        _clearMenuItem = null;
        _autoStartMenuItem = null;
        _installSendToMenuItem = null;
        _removeSendToMenuItem = null;
    }
}
