namespace FileBox.Services;

public interface ITrayService : IDisposable
{
    event EventHandler? ShowShelfRequested;

    event EventHandler? ToggleShelfRequested;

    event EventHandler? ClearShelfRequested;

    event EventHandler? SettingsRequested;

    event EventHandler? InstallSendToRequested;

    event EventHandler? RemoveSendToRequested;

    event EventHandler<bool>? AutoStartRequested;

    event EventHandler? ExitRequested;

    void Initialize();

    void UpdateCount(int count);

    void UpdateAutoStart(bool enabled);

    void UpdateSendToState(bool installed);

    void ShowNotification(string title, string message);
}
