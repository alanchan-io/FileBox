using FileBox.Interop;
using FileBox.Models;

namespace FileBox.Services;

public sealed class ExplorerSelectionService : IExplorerSelectionService
{
    private readonly object _sync = new();
    private readonly ShellApplication _shell = new();
    private ExplorerContext? _lastExplorerContext;

    public ExplorerContext? LastExplorerContext
    {
        get
        {
            lock (_sync)
            {
                return _lastExplorerContext;
            }
        }
    }

    public ExplorerContext? ReadForegroundSelection()
    {
        if (NativeMethods.IsOwnProcessForegroundWindow())
        {
            return null;
        }

        var foreground = NativeMethods.GetForegroundWindow();
        if (!NativeMethods.IsExplorerClass(NativeMethods.GetWindowClassName(foreground)))
        {
            return null;
        }

        var context = _shell.GetForegroundExplorerContext();
        if (context is not null)
        {
            UpdateLastContext(context);
        }

        return context;
    }

    private void UpdateLastContext(ExplorerContext context)
    {
        ExplorerContext updated;
        lock (_sync)
        {
            updated = new ExplorerContext(
                context.WindowHandle,
                context.CurrentFolder ?? _lastExplorerContext?.CurrentFolder,
                context.SelectedPaths);
            _lastExplorerContext = updated;
        }
    }
}
