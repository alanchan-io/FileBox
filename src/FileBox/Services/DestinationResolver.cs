namespace FileBox.Services;

public sealed class DestinationResolver : IDestinationResolver
{
    private readonly IExplorerSelectionService _selectionService;
    private readonly Func<string?, string?> _folderPicker;
    private bool _activationCaptureComplete;
    private string? _capturedForegroundFolder;

    public DestinationResolver(
        IExplorerSelectionService selectionService,
        Func<string?, string?>? folderPicker = null)
    {
        _selectionService = selectionService;
        _folderPicker = folderPicker ?? ShowFolderPicker;
    }

    public string? CaptureForegroundBeforeShelf()
    {
        _activationCaptureComplete = true;
        _capturedForegroundFolder = null;
        try
        {
            var context = _selectionService.ReadForegroundSelection();
            _capturedForegroundFolder = context?.CurrentFolder;
        }
        catch (Exception)
        {
            // A failed foreground read means there is no captured destination.
        }

        return IsUsableFolder(_capturedForegroundFolder)
            ? Path.GetFullPath(_capturedForegroundFolder!)
            : null;
    }

    public void ClearActivationCapture()
    {
        _activationCaptureComplete = false;
        _capturedForegroundFolder = null;
    }

    public string? ResolveDestination(string? preferredFolder = null)
    {
        if (!string.IsNullOrWhiteSpace(preferredFolder))
        {
            return IsUsableFolder(preferredFolder)
                ? Path.GetFullPath(preferredFolder)
                : ChooseFolder(preferredFolder);
        }

        try
        {
            var foregroundContext = _selectionService.ReadForegroundSelection();
            if (IsUsableFolder(foregroundContext?.CurrentFolder))
            {
                return Path.GetFullPath(foregroundContext!.CurrentFolder!);
            }
        }
        catch (Exception)
        {
            // Falling back to the folder picker is expected when Explorer cannot be queried.
        }

        if (_activationCaptureComplete)
        {
            return IsUsableFolder(_capturedForegroundFolder)
                ? Path.GetFullPath(_capturedForegroundFolder!)
                : ChooseFolder(_capturedForegroundFolder);
        }

        return ChooseFolder(preferredFolder);
    }

    public string? ChooseFolder(string? initialFolder = null)
    {
        return _folderPicker(initialFolder);
    }

    private string? ShowFolderPicker(string? initialFolder)
    {
        using var dialog = new System.Windows.Forms.FolderBrowserDialog
        {
            Description = "選擇要接收項目的資料夾",
            UseDescriptionForTitle = true,
            ShowNewFolderButton = true
        };

        if (IsUsableFolder(initialFolder))
        {
            dialog.SelectedPath = initialFolder;
        }
        else
        {
            var cached = _selectionService.LastExplorerContext?.CurrentFolder;
            if (IsUsableFolder(cached))
            {
                dialog.SelectedPath = cached;
            }
        }

        var owner = GetDialogOwner();
        var result = owner is null
            ? dialog.ShowDialog()
            : dialog.ShowDialog(owner);
        return result == System.Windows.Forms.DialogResult.OK &&
               IsUsableFolder(dialog.SelectedPath)
            ? Path.GetFullPath(dialog.SelectedPath)
            : null;
    }

    private static System.Windows.Forms.IWin32Window? GetDialogOwner()
    {
        var window = System.Windows.Application.Current?.MainWindow;
        if (window is null)
        {
            return null;
        }

        var handle = new System.Windows.Interop.WindowInteropHelper(window).Handle;
        return handle == nint.Zero
            ? null
            : new NativeDialogOwner(handle);
    }

    private static bool IsUsableFolder(string? path)
    {
        if (string.IsNullOrWhiteSpace(path))
        {
            return false;
        }

        try
        {
            return Directory.Exists(Path.GetFullPath(path));
        }
        catch (Exception ex) when (
            ex is ArgumentException or NotSupportedException or PathTooLongException or
            UnauthorizedAccessException or IOException)
        {
            return false;
        }
    }

    private sealed class NativeDialogOwner(nint handle) :
        System.Windows.Forms.IWin32Window
    {
        public nint Handle { get; } = handle;
    }
}
