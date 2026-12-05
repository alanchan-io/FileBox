using System.Windows;
using FileBox.Services;

namespace FileBox.Tests;

public sealed class SendToFirstRunPromptServiceTests
{
    [Fact]
    public void PromptIfNeeded_UnpromptedAndMissing_ShowsNoOwnerPromptOnlyOnce()
    {
        using var directory = new TestDirectory();
        var settings = new SettingsService(
            Path.Combine(directory.Path, "settings.json"));
        _ = settings.Load();
        var shortcuts = new FakeShortcutService
        {
            IsInstalledValue = false
        };
        var dialogBackend = new FakeDialogBackend
        {
            Result = MessageBoxResult.No
        };
        var dialogs = new UserDialogService(dialogBackend);
        var service = new SendToFirstRunPromptService(
            settings,
            shortcuts,
            dialogs,
            new SilentLogService());

        var first = service.PromptIfNeeded(shelf: null);
        var second = service.PromptIfNeeded(shelf: null);

        Assert.True(first.PromptWasShown);
        Assert.False(first.IsInstalled);
        Assert.False(second.PromptWasShown);
        Assert.Equal(1, dialogBackend.UnownedCallCount);
        Assert.Equal(0, dialogBackend.OwnedCallCount);
        Assert.Equal(0, shortcuts.InstallCallCount);
        Assert.True(settings.Current.SendToPromptShown);
    }

    [Fact]
    public void PromptIfNeeded_AlreadyInstalled_SkipsPromptAndPersistsShown()
    {
        using var directory = new TestDirectory();
        var settings = new SettingsService(
            Path.Combine(directory.Path, "settings.json"));
        _ = settings.Load();
        var shortcuts = new FakeShortcutService
        {
            IsInstalledValue = true
        };
        var dialogs = new FakeDialogService();
        var service = new SendToFirstRunPromptService(
            settings,
            shortcuts,
            dialogs,
            new SilentLogService());

        var result = service.PromptIfNeeded(shelf: null);

        Assert.False(result.PromptWasShown);
        Assert.True(result.IsInstalled);
        Assert.Empty(dialogs.Owners);
        Assert.True(settings.Current.SendToPromptShown);
    }

    [Fact]
    public void PromptIfNeeded_UserAccepts_InstallsShortcut()
    {
        using var directory = new TestDirectory();
        var settings = new SettingsService(
            Path.Combine(directory.Path, "settings.json"));
        _ = settings.Load();
        var shortcuts = new FakeShortcutService
        {
            IsInstalledValue = false
        };
        var dialogs = new FakeDialogService
        {
            Result = MessageBoxResult.Yes
        };
        var service = new SendToFirstRunPromptService(
            settings,
            shortcuts,
            dialogs,
            new SilentLogService());

        var result = service.PromptIfNeeded(shelf: null);

        Assert.True(result.PromptWasShown);
        Assert.True(result.IsInstalled);
        Assert.Null(result.InstallError);
        Assert.Equal(1, shortcuts.InstallCallCount);
        Assert.True(settings.Current.SendToPromptShown);
    }

    private sealed class FakeDialogService : IUserDialogService
    {
        public MessageBoxResult Result { get; set; } = MessageBoxResult.No;

        public List<Window?> Owners { get; } = [];

        public MessageBoxResult Show(
            Window? owner,
            string message,
            string caption,
            MessageBoxButton button,
            MessageBoxImage image,
            MessageBoxResult defaultResult)
        {
            Owners.Add(owner);
            return Result;
        }
    }

    private sealed class FakeDialogBackend : IUserDialogBackend
    {
        public MessageBoxResult Result { get; set; } = MessageBoxResult.No;

        public int UnownedCallCount { get; private set; }

        public int OwnedCallCount { get; private set; }

        public MessageBoxResult Show(
            string message,
            string caption,
            MessageBoxButton button,
            MessageBoxImage image,
            MessageBoxResult defaultResult)
        {
            UnownedCallCount++;
            return Result;
        }

        public MessageBoxResult Show(
            Window owner,
            string message,
            string caption,
            MessageBoxButton button,
            MessageBoxImage image,
            MessageBoxResult defaultResult)
        {
            OwnedCallCount++;
            return Result;
        }
    }

    private sealed class FakeShortcutService : ISendToShortcutService
    {
        public string ShortcutPath => string.Empty;

        public bool IsInstalledValue { get; set; }

        public int InstallCallCount { get; private set; }

        public bool IsInstalled()
        {
            return IsInstalledValue;
        }

        public void Install()
        {
            InstallCallCount++;
            IsInstalledValue = true;
        }

        public void Remove()
        {
            IsInstalledValue = false;
        }
    }

    private sealed class SilentLogService : ILogService
    {
        public string LogPath => string.Empty;

        public void Info(string message)
        {
        }

        public void Error(string context, Exception exception)
        {
        }
    }
}
