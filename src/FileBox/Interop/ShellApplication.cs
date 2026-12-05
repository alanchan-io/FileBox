using System.Runtime.InteropServices;
using FileBox.Models;

namespace FileBox.Interop;

internal sealed class ShellApplication
{
    public ExplorerContext? GetForegroundExplorerContext()
    {
        var foreground = NativeMethods.GetForegroundWindow();
        if (foreground == nint.Zero ||
            !NativeMethods.IsExplorerClass(NativeMethods.GetWindowClassName(foreground)))
        {
            return null;
        }

        return ReadContext(foreground, readSelection: true);
    }

    public ExplorerContext? GetExplorerContext(nint windowHandle, bool readSelection)
    {
        if (windowHandle == nint.Zero)
        {
            return null;
        }

        return ReadContext(windowHandle, readSelection);
    }

    private static ExplorerContext? ReadContext(nint targetWindowHandle, bool readSelection)
    {
        object? shell = null;
        object? windows = null;
        object? window = null;
        object? document = null;
        object? folder = null;
        object? self = null;
        object? selectedItems = null;
        object? item = null;

        try
        {
            var shellType = Type.GetTypeFromProgID("Shell.Application");
            if (shellType is null)
            {
                return null;
            }

            shell = Activator.CreateInstance(shellType);
            if (shell is null)
            {
                return null;
            }

            dynamic shellDispatch = shell;
            windows = shellDispatch.Windows();
            if (windows is null)
            {
                return null;
            }

            dynamic windowsDispatch = windows;
            var count = Convert.ToInt32(windowsDispatch.Count);
            for (var index = 0; index < count; index++)
            {
                window = windowsDispatch.Item(index);
                if (window is null)
                {
                    continue;
                }

                dynamic windowDispatch = window;
                var candidateHandle = new nint(Convert.ToInt64(windowDispatch.HWND));
                if (candidateHandle != targetWindowHandle)
                {
                    ReleaseCom(window);
                    window = null;
                    continue;
                }

                document = windowDispatch.Document;
                if (document is null)
                {
                    ReleaseCom(window);
                    window = null;
                    continue;
                }

                dynamic documentDispatch = document;
                folder = documentDispatch.Folder;
                self = folder is null ? null : ((dynamic)folder).Self;
                var currentFolder = self is null
                    ? TryReadLocationUrl(windowDispatch)
                    : TryReadPath((dynamic)self);

                var selectedPaths = new List<string>();
                if (readSelection)
                {
                    selectedItems = documentDispatch.SelectedItems();
                    if (selectedItems is not null)
                    {
                        dynamic selectedDispatch = selectedItems;
                        var selectedCount = Convert.ToInt32(selectedDispatch.Count);
                        for (var selectedIndex = 0; selectedIndex < selectedCount; selectedIndex++)
                        {
                            item = selectedDispatch.Item(selectedIndex);
                            if (item is null)
                            {
                                continue;
                            }

                            var path = TryReadPath((dynamic)item);
                            if (!string.IsNullOrWhiteSpace(path))
                            {
                                selectedPaths.Add(path);
                            }

                            ReleaseCom(item);
                            item = null;
                        }
                    }
                }

                selectedPaths.Sort(StringComparer.OrdinalIgnoreCase);
                return new ExplorerContext(
                    candidateHandle,
                    string.IsNullOrWhiteSpace(currentFolder) ? null : currentFolder,
                    selectedPaths);
            }

            return null;
        }
        catch (Exception ex) when (
            ex is COMException or InvalidCastException or FormatException or
            OverflowException or ArgumentException or NotSupportedException or
            Microsoft.CSharp.RuntimeBinder.RuntimeBinderException)
        {
            throw new ExplorerSelectionException("無法讀取檔案總管的選取項目。", ex);
        }
        finally
        {
            ReleaseCom(item);
            ReleaseCom(selectedItems);
            ReleaseCom(self);
            ReleaseCom(folder);
            ReleaseCom(document);
            ReleaseCom(window);
            ReleaseCom(windows);
            ReleaseCom(shell);
        }
    }

    private static string? TryReadLocationUrl(dynamic window)
    {
        try
        {
            string? locationText = Convert.ToString((object)window.LocationURL);
            Uri? uri = null;
            if (string.IsNullOrWhiteSpace(locationText) ||
                !Uri.TryCreate(locationText, UriKind.Absolute, out uri) ||
                !uri.IsFile)
            {
                return null;
            }

            return uri.LocalPath;
        }
        catch (Exception)
        {
            return null;
        }
    }

    private static string? TryReadPath(dynamic dispatch)
    {
        try
        {
            return Convert.ToString(dispatch.Path);
        }
        catch (Exception)
        {
            return null;
        }
    }

    private static void ReleaseCom(object? value)
    {
        if (value is not null && Marshal.IsComObject(value))
        {
            try
            {
                _ = Marshal.FinalReleaseComObject(value);
            }
            catch (Exception ex) when (
                ex is ArgumentException or InvalidComObjectException or COMException)
            {
                // The RCW may already have been released by the COM server.
            }
        }
    }
}

public sealed class ExplorerSelectionException : Exception
{
    public ExplorerSelectionException(string message, Exception innerException)
        : base(message, innerException)
    {
    }
}
