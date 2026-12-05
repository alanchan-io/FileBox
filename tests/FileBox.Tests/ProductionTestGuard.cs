using System.Diagnostics;

namespace FileBox.Tests;

internal static class ProductionTestGuard
{
    public static void EnsureNoExistingFileBoxInstance()
    {
        var processes = Process.GetProcessesByName("FileBox");
        try
        {
            var message = CreateExistingInstanceMessage(
                processes.Select(process => process.Id));
            if (message is not null)
            {
                throw new InvalidOperationException(message);
            }
        }
        finally
        {
            foreach (var process in processes)
            {
                process.Dispose();
            }
        }
    }

    public static string? CreateExistingInstanceMessage(
        IEnumerable<int> processIds)
    {
        var ids = processIds
            .Where(id => id > 0)
            .Distinct()
            .Order()
            .ToArray();
        return ids.Length == 0
            ? null
            : $"FileBox is already running (PID {string.Join(", ", ids)}); " +
              "close it before running production tests.";
    }
}
