namespace FileBox.Models;

public sealed class AppSettings
{
    public TransferMode DefaultMode { get; set; } = TransferMode.Copy;

    public bool KeepAfterCopy { get; set; } = true;

    public bool AutoStart { get; set; }

    public bool SendToPromptShown { get; set; }

    public string Hotkey { get; set; } = "Ctrl+Alt+Space";

    public AppSettings Clone()
    {
        return new AppSettings
        {
            DefaultMode = DefaultMode,
            KeepAfterCopy = KeepAfterCopy,
            AutoStart = AutoStart,
            SendToPromptShown = SendToPromptShown,
            Hotkey = Hotkey
        };
    }

    public void CopyFrom(AppSettings other)
    {
        DefaultMode = other.DefaultMode;
        KeepAfterCopy = other.KeepAfterCopy;
        AutoStart = other.AutoStart;
        SendToPromptShown = other.SendToPromptShown;
        Hotkey = other.Hotkey;
    }
}
