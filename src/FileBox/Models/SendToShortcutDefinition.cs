namespace FileBox.Models;

public sealed record SendToShortcutDefinition(
    string TargetPath,
    string Arguments,
    string WorkingDirectory);
