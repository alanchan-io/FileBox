namespace FileBox.Models;

public sealed class ShelfItem
{
    public required string FullPath { get; init; }

    public bool IsDirectory { get; init; }

    public long? Size { get; init; }

    public DateTimeOffset AddedAt { get; init; } = DateTimeOffset.Now;

    public bool IsMissing { get; set; }
}
