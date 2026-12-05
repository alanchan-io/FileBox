namespace FileBox.Services;

public interface IHotkeyService : IDisposable
{
    bool IsRegistered { get; }

    int LastWin32Error { get; }

    event EventHandler? ToggleRequested;

    bool Register();
}
