using Microsoft.Win32;

namespace FileBox.Services;

public sealed class StartupService : IStartupService
{
    private const string RunKeyPath = @"Software\Microsoft\Windows\CurrentVersion\Run";
    private const string ValueName = "FileBox";

    public bool HasRegistration()
    {
        using var key = Registry.CurrentUser.OpenSubKey(RunKeyPath, writable: false);
        return key?.GetValue(ValueName) is string value &&
               !string.IsNullOrWhiteSpace(value);
    }

    public bool IsEnabled()
    {
        using var key = Registry.CurrentUser.OpenSubKey(RunKeyPath, writable: false);
        return key?.GetValue(ValueName) is string value &&
               IsCurrentExecutable(value, Environment.ProcessPath);
    }

    public void SetEnabled(bool enabled)
    {
        using var key = Registry.CurrentUser.CreateSubKey(RunKeyPath, writable: true);
        if (enabled)
        {
            var executable = Environment.ProcessPath;
            if (string.IsNullOrWhiteSpace(executable))
            {
                throw new InvalidOperationException("無法取得 FileBox 執行檔路徑。");
            }

            key.SetValue(ValueName, $"\"{executable}\"", RegistryValueKind.String);
        }
        else
        {
            key.DeleteValue(ValueName, throwOnMissingValue: false);
        }
    }

    internal static bool IsCurrentExecutable(
        string? registeredCommand,
        string? currentExecutable)
    {
        if (string.IsNullOrWhiteSpace(registeredCommand) ||
            string.IsNullOrWhiteSpace(currentExecutable))
        {
            return false;
        }

        var registered = registeredCommand.Trim();
        if (registered.Length >= 2 &&
            registered[0] == '"' &&
            registered[^1] == '"')
        {
            registered = registered[1..^1];
        }

        try
        {
            return string.Equals(
                Path.GetFullPath(registered),
                Path.GetFullPath(currentExecutable),
                StringComparison.OrdinalIgnoreCase);
        }
        catch (Exception ex) when (
            ex is ArgumentException or NotSupportedException or PathTooLongException)
        {
            return false;
        }
    }
}
