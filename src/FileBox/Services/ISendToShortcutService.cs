namespace FileBox.Services;

public interface ISendToShortcutService
{
    string ShortcutPath { get; }

    bool IsInstalled();

    void Install();

    void Remove();
}
