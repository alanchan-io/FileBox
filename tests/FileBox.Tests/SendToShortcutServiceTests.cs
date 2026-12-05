using System.Runtime.InteropServices;
using FileBox.Models;
using FileBox.Services;

namespace FileBox.Tests;

public sealed class SendToShortcutServiceTests
{
    [Fact]
    public void Install_WritesExpectedTargetArgumentsAndWorkingDirectory()
    {
        using var directory = new TestDirectory();
        var sendToDirectory = directory.CreateDirectory("SendTo");
        var writer = new RecordingShortcutWriter();
        var service = new SendToShortcutService(
            sendToDirectory,
            @"C:\Apps\FileBox.exe",
            @"C:\Apps",
            writer);

        service.Install();

        Assert.Equal(
            Path.Combine(sendToDirectory, "FileBox.lnk"),
            service.ShortcutPath);
        Assert.True(service.IsInstalled());
        var definition = Assert.IsType<SendToShortcutDefinition>(
            writer.Definition);
        Assert.Equal(@"C:\Apps\FileBox.exe", definition.TargetPath);
        Assert.Equal("--add", definition.Arguments);
        Assert.Equal(@"C:\Apps", definition.WorkingDirectory);
    }

    [Fact]
    public void Remove_DeletesOnlyFileBoxShortcut()
    {
        using var directory = new TestDirectory();
        var sendToDirectory = directory.CreateDirectory("SendTo");
        var otherShortcut = directory.CreateFile(
            "SendTo/KeepMe.lnk",
            "other");
        var writer = new RecordingShortcutWriter();
        var service = new SendToShortcutService(
            sendToDirectory,
            @"C:\Apps\FileBox.exe",
            @"C:\Apps",
            writer);
        service.Install();

        service.Remove();

        Assert.False(File.Exists(service.ShortcutPath));
        Assert.True(File.Exists(otherShortcut));
    }

    [Fact]
    public void StaleTarget_IsNotInstalledAndInstallRepairsIt()
    {
        using var directory = new TestDirectory();
        var sendToDirectory = directory.CreateDirectory("SendTo");
        var shortcutPath = Path.Combine(sendToDirectory, "FileBox.lnk");
        var writer = new WScriptShortcutWriter();
        writer.Write(
            shortcutPath,
            new SendToShortcutDefinition(
                @"C:\Old\FileBox.exe",
                "--add",
                @"C:\Old"));
        var currentExecutable = Environment.ProcessPath!;
        var service = new SendToShortcutService(
            sendToDirectory,
            currentExecutable,
            Path.GetDirectoryName(currentExecutable),
            writer);

        Assert.False(service.IsInstalled());
        service.Install();

        Assert.True(service.IsInstalled());
        var repaired = Assert.IsType<SendToShortcutDefinition>(
            writer.Read(shortcutPath));
        Assert.Equal(currentExecutable, repaired.TargetPath);
        Assert.Equal("--add", repaired.Arguments);
    }

    [Fact]
    public void FailedWriter_RemovesPartialShortcut()
    {
        using var directory = new TestDirectory();
        var sendToDirectory = directory.CreateDirectory("SendTo");
        var service = new SendToShortcutService(
            sendToDirectory,
            @"C:\Apps\FileBox.exe",
            @"C:\Apps",
            new FailingShortcutWriter());

        Assert.Throws<IOException>(() => service.Install());
        Assert.False(File.Exists(service.ShortcutPath));
        Assert.False(service.IsInstalled());
    }

    [Fact]
    public void WScriptWriter_CreatesReadableWindowsShortcut()
    {
        using var directory = new TestDirectory();
        var sendToDirectory = directory.CreateDirectory("SendTo");
        var executable = Environment.ProcessPath ??
                         throw new InvalidOperationException("No process path.");
        var workingDirectory = Path.GetDirectoryName(executable)!;
        var service = new SendToShortcutService(
            sendToDirectory,
            executable,
            workingDirectory);

        service.Install();

        object? shell = null;
        object? shortcut = null;
        try
        {
            var shellType = Type.GetTypeFromProgID("WScript.Shell");
            shell = shellType is null ? null : Activator.CreateInstance(shellType);
            Assert.NotNull(shell);
            dynamic shellDispatch = shell!;
            shortcut = shellDispatch.CreateShortcut(service.ShortcutPath);
            dynamic shortcutDispatch = shortcut;
            Assert.Equal(executable, (string)shortcutDispatch.TargetPath);
            Assert.Equal("--add", (string)shortcutDispatch.Arguments);
            Assert.Equal(
                workingDirectory,
                (string)shortcutDispatch.WorkingDirectory);
        }
        finally
        {
            ReleaseCom(shortcut);
            ReleaseCom(shell);
        }
    }

    private static void ReleaseCom(object? value)
    {
        if (value is not null && Marshal.IsComObject(value))
        {
            _ = Marshal.FinalReleaseComObject(value);
        }
    }

    private sealed class RecordingShortcutWriter : IShortcutWriter
    {
        public SendToShortcutDefinition? Definition { get; private set; }

        public void Write(
            string shortcutPath,
            SendToShortcutDefinition definition)
        {
            Definition = definition;
            File.WriteAllText(shortcutPath, "shortcut");
        }

        public SendToShortcutDefinition? Read(string shortcutPath)
        {
            return Definition;
        }
    }

    private sealed class FailingShortcutWriter : IShortcutWriter
    {
        public void Write(
            string shortcutPath,
            SendToShortcutDefinition definition)
        {
            File.WriteAllText(shortcutPath, "partial");
            throw new IOException("simulated");
        }

        public SendToShortcutDefinition? Read(string shortcutPath) => null;
    }
}
