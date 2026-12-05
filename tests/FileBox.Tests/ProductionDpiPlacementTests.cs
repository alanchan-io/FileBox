using System.Diagnostics;
using System.Runtime.InteropServices;
using System.Text;
using System.Text.Json;
using System.Windows.Automation;
using FileBox.Interop;
using Xunit.Abstractions;

namespace FileBox.Tests;

public sealed class ProductionDpiPlacementTests
{
    private readonly ITestOutputHelper _output;

    public ProductionDpiPlacementTests(ITestOutputHelper output)
    {
        _output = output;
    }

    [Fact]
    public void ProductionExecutable_KeepsExpandedAndCollapsedWindowInsideWorkArea()
    {
        ProductionTestGuard.EnsureNoExistingFileBoxInstance();
        var previousDpiContext = SetThreadDpiAwarenessContext(new nint(-4));
        var repository = FindRepositoryRoot();
        var executable = Path.Combine(
            repository,
            "src",
            "FileBox",
            "bin",
            "Debug",
            "net10.0-windows",
            "FileBox.exe");
        Assert.True(File.Exists(executable), executable);
        var firstPath = Path.Combine(repository, "DESIGN.md");
        var secondPath = Path.Combine(repository, "README.md");
        using var process = Process.Start(new ProcessStartInfo
        {
            FileName = executable,
            WorkingDirectory = repository,
            UseShellExecute = false,
            ArgumentList =
            {
                "--add",
                firstPath,
                secondPath
            }
        }) ?? throw new InvalidOperationException("FileBox did not start.");

        try
        {
            var hwnd = WaitForShelfWindow(
                process.Id,
                TimeSpan.FromSeconds(8),
                out var lookupDiagnostics);
            Assert.True(
                hwnd != nint.Zero,
                $"Shelf window not found. Candidates:\n{lookupDiagnostics}");
            var monitor = NativeMethods.MonitorFromWindow(
                hwnd,
                NativeMethods.MonitorDefaultToNearest);
            var monitorInfo = NativeMethods.MonitorInfo.Create();
            Assert.True(NativeMethods.GetMonitorInfo(monitor, ref monitorInfo));
            var dpi = NativeMethods.GetDpiForWindow(hwnd);

            Assert.True(
                SpinWait.SpinUntil(
                    () =>
                    {
                        if (!NativeMethods.GetWindowRect(hwnd, out var current))
                        {
                            return false;
                        }

                        return current.Right - current.Left >= 400 &&
                               current.Bottom - current.Top >= 300 &&
                               current.Right >= monitorInfo.Work.Right - 30;
                    },
                    TimeSpan.FromSeconds(5)));
            Assert.True(NativeMethods.GetWindowRect(hwnd, out var expanded));
            AssertInside(expanded, monitorInfo.Work);
            Assert.InRange(
                monitorInfo.Work.Right - expanded.Right,
                0,
                30);
            _output.WriteLine(
                $"production expanded: dpi={dpi}; work=" +
                $"{monitorInfo.Work.Left},{monitorInfo.Work.Top}," +
                $"{monitorInfo.Work.Right},{monitorInfo.Work.Bottom}; rect=" +
                $"{expanded.Left},{expanded.Top},{expanded.Right},{expanded.Bottom}");

            var root = AutomationElement.FromHandle(hwnd);
            var collapseButton = root.FindFirst(
                TreeScope.Descendants,
                new PropertyCondition(
                    AutomationElement.NameProperty,
                    "收起暫存架"));
            Assert.NotNull(collapseButton);
            var invoke = (InvokePattern)collapseButton.GetCurrentPattern(
                InvokePattern.Pattern);
            invoke.Invoke();

            Assert.True(
                SpinWait.SpinUntil(
                    () =>
                    {
                        if (!NativeMethods.GetWindowRect(hwnd, out var current))
                        {
                            return false;
                        }

                        return current.Right - current.Left < 100 &&
                               current.Bottom - current.Top < 200 &&
                               current.Right >= monitorInfo.Work.Right - 30;
                    },
                    TimeSpan.FromSeconds(3)));
            Assert.True(NativeMethods.GetWindowRect(hwnd, out var collapsed));
            AssertInside(collapsed, monitorInfo.Work);
            Assert.InRange(
                monitorInfo.Work.Right - collapsed.Right,
                0,
                30);
            _output.WriteLine(
                $"production collapsed: dpi={dpi}; work=" +
                $"{monitorInfo.Work.Left},{monitorInfo.Work.Top}," +
                $"{monitorInfo.Work.Right},{monitorInfo.Work.Bottom}; rect=" +
                $"{collapsed.Left},{collapsed.Top},{collapsed.Right},{collapsed.Bottom}");
        }
        finally
        {
            if (!process.HasExited)
            {
                process.Kill(entireProcessTree: true);
                _ = process.WaitForExit(3000);
            }

            _ = SetThreadDpiAwarenessContext(previousDpiContext);
        }
    }

    [Fact]
    public void ProductionExecutable_LoadsManifestAndShowsItems()
    {
        ProductionTestGuard.EnsureNoExistingFileBoxInstance();
        var previousDpiContext = SetThreadDpiAwarenessContext(new nint(-4));
        var repository = FindRepositoryRoot();
        var executable = Path.Combine(
            repository,
            "src",
            "FileBox",
            "bin",
            "Debug",
            "net10.0-windows",
            "FileBox.exe");
        using var testDirectory = new TestDirectory();
        var manifestPath = Path.Combine(testDirectory.Path, "manifest.json");
        var firstPath = Path.Combine(repository, "DESIGN.md");
        var secondPath = Path.Combine(repository, "README.md");
        File.WriteAllText(
            manifestPath,
            JsonSerializer.Serialize(new[] { firstPath, secondPath }));
        using var process = Process.Start(new ProcessStartInfo
        {
            FileName = executable,
            WorkingDirectory = repository,
            UseShellExecute = false,
            ArgumentList =
            {
                "--manifest",
                manifestPath
            }
        }) ?? throw new InvalidOperationException("FileBox did not start.");

        try
        {
            var hwnd = WaitForShelfWindow(
                process.Id,
                TimeSpan.FromSeconds(8),
                out var lookupDiagnostics);
            Assert.True(
                hwnd != nint.Zero,
                $"Shelf window not found. Candidates:\n{lookupDiagnostics}");
            var root = AutomationElement.FromHandle(hwnd);
            string[] elementNames = [];
            Assert.True(
                SpinWait.SpinUntil(
                    () =>
                    {
                        var elements = root.FindAll(
                            TreeScope.Descendants,
                            Condition.TrueCondition);
                        elementNames = elements
                            .Cast<AutomationElement>()
                            .Select(element => element.Current.Name)
                            .Where(name => !string.IsNullOrWhiteSpace(name))
                            .ToArray();
                        return elementNames.Contains("2 個項目") &&
                               elementNames.Contains("DESIGN.md") &&
                               elementNames.Contains("README.md") &&
                               elementNames.Contains("已加入 2 個項目");
                    },
                    TimeSpan.FromSeconds(5)),
                $"Manifest items were not visible. UI names: {string.Join(" | ", elementNames)}");
            _output.WriteLine(
                "production manifest: items=DESIGN.md,README.md; count=2; " +
                "status=已加入 2 個項目");
        }
        finally
        {
            if (!process.HasExited)
            {
                process.Kill(entireProcessTree: true);
                _ = process.WaitForExit(3000);
            }

            _ = SetThreadDpiAwarenessContext(previousDpiContext);
        }
    }

    private static void AssertInside(
        NativeMethods.NativeRect rect,
        NativeMethods.NativeRect work)
    {
        Assert.True(rect.Left >= work.Left);
        Assert.True(rect.Top >= work.Top);
        Assert.True(rect.Right <= work.Right);
        Assert.True(rect.Bottom <= work.Bottom);
    }

    private static nint WaitForShelfWindow(
        int processId,
        TimeSpan timeout,
        out string diagnostics)
    {
        var found = nint.Zero;
        var latestDiagnostics = string.Empty;
        var completed = SpinWait.SpinUntil(
            () =>
            {
                var candidates = new List<string>();
                EnumWindows(
                    (window, _) =>
                    {
                        GetWindowThreadProcessId(window, out var ownerProcessId);
                        if (ownerProcessId != processId ||
                            !IsWindowVisible(window))
                        {
                            return true;
                        }

                        var title = new StringBuilder(256);
                        _ = GetWindowText(window, title, title.Capacity);
                        var className = new StringBuilder(256);
                        _ = GetClassName(window, className, className.Capacity);
                        var automationId = string.Empty;
                        try
                        {
                            automationId = AutomationElement
                                .FromHandle(window)
                                .Current.AutomationId;
                        }
                        catch (ElementNotAvailableException)
                        {
                        }

                        var titleText = title.ToString();
                        var classText = className.ToString();
                        candidates.Add(
                            $"process={ownerProcessId}; " +
                            $"hwnd=0x{window.ToInt64():X}; class={classText}; " +
                            $"automationId={automationId}; title={titleText}");
                        if (string.Equals(
                                automationId,
                                "FileBoxShelfWindow",
                                StringComparison.Ordinal))
                        {
                            found = window;
                            return false;
                        }

                        return true;
                    },
                    nint.Zero);
                latestDiagnostics = candidates.Count == 0
                    ? "No visible top-level process windows."
                    : string.Join(Environment.NewLine, candidates);
                return found != nint.Zero;
            },
            timeout);
        diagnostics = latestDiagnostics;
        return completed ? found : nint.Zero;
    }

    private static string FindRepositoryRoot()
    {
        var directory = new DirectoryInfo(AppContext.BaseDirectory);
        while (directory is not null)
        {
            if (File.Exists(Path.Combine(directory.FullName, "FileBox.sln")))
            {
                return directory.FullName;
            }

            directory = directory.Parent;
        }

        throw new DirectoryNotFoundException("Repository root not found.");
    }

    private delegate bool EnumWindowsCallback(nint hwnd, nint lParam);

    [DllImport("user32.dll")]
    [return: MarshalAs(UnmanagedType.Bool)]
    private static extern bool EnumWindows(
        EnumWindowsCallback callback,
        nint lParam);

    [DllImport("user32.dll")]
    private static extern uint GetWindowThreadProcessId(
        nint hwnd,
        out uint processId);

    [DllImport("user32.dll")]
    private static extern nint SetThreadDpiAwarenessContext(nint context);

    [DllImport("user32.dll")]
    [return: MarshalAs(UnmanagedType.Bool)]
    private static extern bool IsWindowVisible(nint hwnd);

    [DllImport("user32.dll", CharSet = CharSet.Unicode)]
    private static extern int GetWindowText(
        nint hwnd,
        StringBuilder text,
        int maxCount);

    [DllImport("user32.dll", CharSet = CharSet.Unicode)]
    private static extern int GetClassName(
        nint hwnd,
        StringBuilder text,
        int maxCount);
}
