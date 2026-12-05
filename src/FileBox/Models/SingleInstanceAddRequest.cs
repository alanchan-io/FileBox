namespace FileBox.Models;

public sealed record SingleInstanceAddRequest(
    IReadOnlyList<string> Paths);
