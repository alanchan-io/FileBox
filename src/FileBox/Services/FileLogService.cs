using System.Text;
using System.Diagnostics;

namespace FileBox.Services;

public sealed class FileLogService : ILogService
{
    private readonly object _sync = new();

    public FileLogService(string? logPath = null)
    {
        LogPath = logPath ?? Path.Combine(
            Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData),
            "FileBox",
            "logs",
            "filebox.log");
    }

    public string LogPath { get; }

    public void Info(string message)
    {
        Write("INFO", message);
    }

    public void Error(string context, Exception exception)
    {
        // Exception.Message and StackTrace can contain source-file or user paths.
        // Record only type/method names and the HRESULT by default.
        var stack = FormatStack(exception);

        Write(
            "ERROR",
            $"{context}；{exception.GetType().Name}；HRESULT=0x{exception.HResult:X8}" +
            (string.IsNullOrWhiteSpace(stack) ? string.Empty : $"；{stack}"));
    }

    private void Write(string level, string message)
    {
        try
        {
            lock (_sync)
            {
                var directory = Path.GetDirectoryName(LogPath);
                if (!string.IsNullOrEmpty(directory))
                {
                    Directory.CreateDirectory(directory);
                }

                var line = $"{DateTimeOffset.Now:O} [{level}] {message}{Environment.NewLine}";
                File.AppendAllText(LogPath, line, new UTF8Encoding(false));
            }
        }
        catch (Exception)
        {
            // Logging must remain best-effort and never take down the application.
        }
    }

    private static string FormatStack(Exception exception)
    {
        var trace = new StackTrace(exception, fNeedFileInfo: false);
        var methods = trace.GetFrames()
            .Select(frame => frame.GetMethod())
            .Where(method => method is not null)
            .Select(method =>
                $"{method!.DeclaringType?.FullName ?? "<unknown>"}.{method.Name}")
            .Take(12)
            .ToArray();
        return methods.Length == 0
            ? string.Empty
            : string.Join(" | ", methods);
    }
}
