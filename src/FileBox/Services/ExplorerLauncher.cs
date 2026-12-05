using System.Diagnostics;

namespace FileBox.Services;

public sealed class ExplorerLauncher : IExplorerLauncher
{
    public void OpenFolder(string path)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(path);

        var startInfo = new ProcessStartInfo
        {
            FileName = "explorer.exe",
            UseShellExecute = false
        };
        startInfo.ArgumentList.Add(path);
        using var process = Process.Start(startInfo) ??
                            throw new InvalidOperationException(
                                "無法啟動檔案總管。");
    }
}
