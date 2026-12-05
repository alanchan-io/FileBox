using FileBox.Models;

namespace FileBox.Services;

public interface IShortcutWriter
{
    void Write(
        string shortcutPath,
        SendToShortcutDefinition definition);

    SendToShortcutDefinition? Read(string shortcutPath);
}
