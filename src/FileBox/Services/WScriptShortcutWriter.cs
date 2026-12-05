using System.Runtime.InteropServices;
using FileBox.Models;

namespace FileBox.Services;

public sealed class WScriptShortcutWriter : IShortcutWriter
{
    public void Write(
        string shortcutPath,
        SendToShortcutDefinition definition)
    {
        Directory.CreateDirectory(
            Path.GetDirectoryName(shortcutPath) ??
            throw new IOException("SendTo 資料夾路徑無效。"));

        object? shell = null;
        object? shortcut = null;
        try
        {
            var shellType = Type.GetTypeFromProgID("WScript.Shell") ??
                            throw new InvalidOperationException(
                                "找不到 Windows Script Host，無法建立捷徑。");
            shell = Activator.CreateInstance(shellType) ??
                    throw new InvalidOperationException(
                        "無法建立 Windows Script Host 物件。");
            dynamic shellDispatch = shell;
            shortcut = shellDispatch.CreateShortcut(shortcutPath);
            if (shortcut is null)
            {
                throw new InvalidOperationException("無法建立 SendTo 捷徑物件。");
            }

            dynamic shortcutDispatch = shortcut;
            shortcutDispatch.TargetPath = definition.TargetPath;
            shortcutDispatch.Arguments = definition.Arguments;
            shortcutDispatch.WorkingDirectory = definition.WorkingDirectory;
            shortcutDispatch.Save();
        }
        catch
        {
            TryDeletePartialShortcut(shortcutPath);
            throw;
        }
        finally
        {
            ReleaseCom(shortcut);
            ReleaseCom(shell);
        }
    }

    public SendToShortcutDefinition? Read(string shortcutPath)
    {
        if (!File.Exists(shortcutPath))
        {
            return null;
        }

        object? shell = null;
        object? shortcut = null;
        try
        {
            var shellType = Type.GetTypeFromProgID("WScript.Shell") ??
                            throw new InvalidOperationException(
                                "找不到 Windows Script Host。");
            shell = Activator.CreateInstance(shellType) ??
                    throw new InvalidOperationException(
                        "無法建立 Windows Script Host 物件。");
            dynamic shellDispatch = shell;
            shortcut = shellDispatch.CreateShortcut(shortcutPath);
            dynamic shortcutDispatch = shortcut;
            return new SendToShortcutDefinition(
                Convert.ToString((object)shortcutDispatch.TargetPath) ?? string.Empty,
                Convert.ToString((object)shortcutDispatch.Arguments) ?? string.Empty,
                Convert.ToString((object)shortcutDispatch.WorkingDirectory) ?? string.Empty);
        }
        finally
        {
            ReleaseCom(shortcut);
            ReleaseCom(shell);
        }
    }

    private static void TryDeletePartialShortcut(string shortcutPath)
    {
        try
        {
            if (File.Exists(shortcutPath))
            {
                File.Delete(shortcutPath);
            }
        }
        catch (Exception)
        {
            // Preserve the original WScript failure.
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
                // The COM object may already have been released.
            }
        }
    }
}
