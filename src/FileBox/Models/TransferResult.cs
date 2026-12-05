namespace FileBox.Models;

public sealed class TransferResult
{
    public required ShelfItem Item { get; init; }

    public bool Success { get; init; }

    public bool Skipped { get; init; }

    public bool WasCanceled { get; init; }

    public string? DestinationPath { get; init; }

    public string? Error { get; init; }
}
