using System.ComponentModel;
using System.Diagnostics;

namespace FileBox.Tests;

internal static class ProductionTestGuard
{
    public static void EnsureNoExistingFileBoxInstance()
    {
        var processes = Process
            .GetProcesses()
            .Where(IsFileBoxProcess)
            .ToArray();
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

    public static bool IsFileBoxProcessName(string processName)
    {
        return !string.IsNullOrWhiteSpace(processName) &&
               processName.StartsWith(
                   "FileBox",
                   StringComparison.OrdinalIgnoreCase);
    }

    private static bool IsFileBoxProcess(Process process)
    {
        try
        {
            return IsFileBoxProcessName(process.ProcessName);
        }
        catch (Exception ex) when (
            ex is InvalidOperationException or Win32Exception)
        {
            return false;
        }
    }
}
