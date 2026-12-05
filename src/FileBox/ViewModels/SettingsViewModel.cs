using FileBox.Models;
using FileBox.Services;

namespace FileBox.ViewModels;

public sealed class SettingsViewModel : ObservableObject
{
    private readonly ISettingsService _settingsService;
    private TransferMode _defaultMode;
    private bool _keepAfterCopy;
    private bool _autoStart;

    public SettingsViewModel(
        ISettingsService settingsService,
        IStartupService startupService)
    {
        _settingsService = settingsService;
        StartupService = startupService;
        Load();
    }

    private IStartupService StartupService { get; }

    public bool IsCopyMode
    {
        get => _defaultMode == TransferMode.Copy;
        set
        {
            if (value)
            {
                DefaultMode = TransferMode.Copy;
            }
        }
    }

    public bool IsMoveMode
    {
        get => _defaultMode == TransferMode.Move;
        set
        {
            if (value)
            {
                DefaultMode = TransferMode.Move;
            }
        }
    }

    public TransferMode DefaultMode
    {
        get => _defaultMode;
        private set
        {
            if (SetProperty(ref _defaultMode, value))
            {
                OnPropertyChanged(nameof(IsCopyMode));
                OnPropertyChanged(nameof(IsMoveMode));
            }
        }
    }

    public bool KeepAfterCopy
    {
        get => _keepAfterCopy;
        set => SetProperty(ref _keepAfterCopy, value);
    }

    public bool AutoStart
    {
        get => _autoStart;
        set => SetProperty(ref _autoStart, value);
    }

    public string HotkeyText { get; } = "Ctrl+Alt+Space";

    public void Save()
    {
        var previousAutoStart = _settingsService.Current.AutoStart;
        if (previousAutoStart != AutoStart)
        {
            StartupService.SetEnabled(AutoStart);
        }

        try
        {
            _settingsService.Update(settings =>
            {
                settings.DefaultMode = DefaultMode;
                settings.KeepAfterCopy = KeepAfterCopy;
                settings.AutoStart = AutoStart;
            });
        }
        catch
        {
            if (previousAutoStart != AutoStart)
            {
                try
                {
                    StartupService.SetEnabled(previousAutoStart);
                }
                catch (Exception)
                {
                    // Preserve the original save exception for the caller.
                }
            }

            throw;
        }
    }

    private void Load()
    {
        var settings = _settingsService.Current;
        _defaultMode = settings.DefaultMode;
        _keepAfterCopy = settings.KeepAfterCopy;
        _autoStart = settings.AutoStart;
    }
}
