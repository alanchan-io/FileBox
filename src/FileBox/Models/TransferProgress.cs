namespace FileBox.Models;

public sealed record TransferProgress(
    int CompletedCount,
    int TotalCount,
    string DisplayName,
    string Status);
