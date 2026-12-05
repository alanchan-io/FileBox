namespace FileBox.Services;

public sealed class SendToShortcutService : ISendToShortcutService
{
    private const string ShortcutFileName = "FileBox.lnk";
    private readonly string? _executablePath;
    private readonly string? _workingDirectory;
    private readonly IShortcutWriter _writer;

    public SendToShortcutService(
        string? sendToDirectory = null,
        string? executablePath = null,
        string? workingDirectory = null,
        IShortcutWriter? writer = null)
    {
        var directory = sendToDirectory ?? Path.Combine(
            Environment.GetFolderPath(Environment.SpecialFolder.ApplicationData),
            "Microsoft",
            "Windows",
            "SendTo");
        ShortcutPath = Path.Combine(directory, ShortcutFileName);
        _executablePath = executablePath;
        _workingDirectory = workingDirectory;
        _writer = writer ?? new WScriptShortcutWriter();
    }

    public string ShortcutPath { get; }

    public bool IsInstalled()
    {
        if (!File.Exists(ShortcutPath))
        {
            return false;
        }

        try
        {
            var definition = _writer.Read(ShortcutPath);
            var executable = _executablePath ?? Environment.ProcessPath;
            return definition is not null &&
                   IsSamePath(definition.TargetPath, executable) &&
                   string.Equals(
                       definition.Arguments.Trim(),
                       "--add",
                       StringComparison.OrdinalIgnoreCase);
        }
        catch (Exception)
        {
            return false;
        }
    }

    public void Install()
    {
        var executable = _executablePath ?? Environment.ProcessPath;
        if (string.IsNullOrWhiteSpace(executable))
        {
            throw new InvalidOperationException(
                "無法取得 FileBox 執行檔路徑。");
        }

        var workingDirectory = _workingDirectory ??
                               Path.GetDirectoryName(executable);
        if (string.IsNullOrWhiteSpace(workingDirectory))
        {
            throw new InvalidOperationException(
                "無法取得 FileBox 執行檔資料夾。");
        }

        try
        {
            _writer.Write(
                ShortcutPath,
                new Models.SendToShortcutDefinition(
                    executable,
                    "--add",
                    workingDirectory));
        }
        catch
        {
            TryDeletePartialShortcut();
            throw;
        }
    }

    public void Remove()
    {
        if (File.Exists(ShortcutPath))
        {
            File.Delete(ShortcutPath);
        }
    }

    private static bool IsSamePath(string? left, string? right)
    {
        if (string.IsNullOrWhiteSpace(left) ||
            string.IsNullOrWhiteSpace(right))
        {
            return false;
        }

        try
        {
            return string.Equals(
                Path.GetFullPath(left),
                Path.GetFullPath(right),
                StringComparison.OrdinalIgnoreCase);
        }
        catch (Exception ex) when (
            ex is ArgumentException or NotSupportedException or PathTooLongException)
        {
            return false;
        }
    }

    private void TryDeletePartialShortcut()
    {
        try
        {
            if (File.Exists(ShortcutPath))
            {
                File.Delete(ShortcutPath);
            }
        }
        catch (Exception)
        {
            // Preserve the original Install failure.
        }
    }
}
