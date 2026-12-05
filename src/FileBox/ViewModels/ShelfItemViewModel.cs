using System.Diagnostics;
using System.Windows.Media;
using FileBox.Models;
using FileBox.Services;

namespace FileBox.ViewModels;

public sealed class ShelfItemViewModel : ObservableObject
{
    private readonly IItemIconService _iconService;
    private string _sizeText = string.Empty;
    private string _statusText = string.Empty;
    private bool _hasError;
    private ImageSource? _icon;

    public ShelfItemViewModel(ShelfItem item, IItemIconService iconService)
    {
        Item = item;
        _iconService = iconService;
        _sizeText = item.IsDirectory
            ? string.Empty
            : item.Size is long size
                ? FormatSize(size)
                : "正在讀取大小…";
    }

    public ShelfItem Item { get; private set; }

    public string FullPath => Item.FullPath;

    public string DisplayName
    {
        get
        {
            var trimmed = Path.TrimEndingDirectorySeparator(Item.FullPath);
            var name = Path.GetFileName(trimmed);
            return string.IsNullOrWhiteSpace(name) ? Item.FullPath : name;
        }
    }

    public string ParentFolder => Path.GetDirectoryName(FullPath) ?? string.Empty;

    public bool IsDirectory => Item.IsDirectory;

    public bool IsMissing => Item.IsMissing;

    public string SizeText
    {
        get => _sizeText;
        private set => SetProperty(ref _sizeText, value);
    }

    public string IconText => IsMissing ? "⚠" : IsDirectory ? "📁" : "📄";

    public ImageSource? Icon
    {
        get => _icon;
        private set => SetProperty(ref _icon, value);
    }

    public string StatusText
    {
        get => _statusText;
        private set
        {
            if (SetProperty(ref _statusText, value))
            {
                OnPropertyChanged(nameof(HasStatus));
            }
        }
    }

    public bool HasStatus => !string.IsNullOrWhiteSpace(StatusText);

    public bool HasError
    {
        get => _hasError;
        private set => SetProperty(ref _hasError, value);
    }

    public string ToolTipText => IsMissing
        ? $"{FullPath}\n找不到來源，請手動移除。"
        : FullPath;

    public void SyncItem(ShelfItem item)
    {
        Item = item;
        OnPropertyChanged(nameof(Item));
        OnPropertyChanged(nameof(IsDirectory));
        OnPropertyChanged(nameof(IsMissing));
        OnPropertyChanged(nameof(IconText));
        OnPropertyChanged(nameof(ToolTipText));
        OnPropertyChanged(nameof(DisplayName));
        OnPropertyChanged(nameof(ParentFolder));
    }

    public async Task LoadMetadataAsync()
    {
        try
        {
            var result = await Task.Run(() =>
            {
                var isDirectory = Directory.Exists(FullPath);
                var isFile = File.Exists(FullPath);
                long? size = null;
                if (isFile && !isDirectory)
                {
                    try
                    {
                        size = new FileInfo(FullPath).Length;
                    }
                    catch (Exception)
                    {
                        size = null;
                    }
                }

                var icon = isDirectory || isFile
                    ? _iconService.LoadIcon(FullPath, isDirectory)
                    : null;
                return (isDirectory, isFile, size, icon);
            });

            if (result.icon is not null)
            {
                Icon = result.icon;
            }

            if (result.isDirectory)
            {
                SizeText = string.Empty;
            }
            else if (result.size is long size)
            {
                SizeText = FormatSize(size);
            }
            else if (!result.isFile)
            {
                SizeText = string.Empty;
            }
        }
        catch (Exception)
        {
            SizeText = string.Empty;
        }
    }

    public void SetStatus(string? message, bool isError = false)
    {
        StatusText = message ?? string.Empty;
        HasError = isError;
    }

    public async Task<bool> ShowInExplorerAsync()
    {
        try
        {
            var target = FullPath;
            if (!File.Exists(target) && !Directory.Exists(target))
            {
                var parent = Path.GetDirectoryName(target);
                if (string.IsNullOrWhiteSpace(parent) || !Directory.Exists(parent))
                {
                    SetStatus("找不到所在資料夾。", isError: true);
                    return false;
                }

                target = parent;
            }

            var startInfo = new ProcessStartInfo
            {
                FileName = "explorer.exe",
                Arguments = $"/select,\"{target}\"",
                UseShellExecute = true
            };
            _ = Process.Start(startInfo);
            await Task.CompletedTask;
            return true;
        }
        catch (Exception)
        {
            SetStatus("無法開啟檔案總管。", isError: true);
            return false;
        }
    }

    private static string FormatSize(long bytes)
    {
        string[] units = ["B", "KB", "MB", "GB", "TB"];
        var value = (double)bytes;
        var unitIndex = 0;
        while (value >= 1024 && unitIndex < units.Length - 1)
        {
            value /= 1024;
            unitIndex++;
        }

        return unitIndex == 0
            ? $"{bytes} B"
            : $"{value:0.#} {units[unitIndex]}";
    }
}
