namespace FileBox.Services;

public sealed record StagingAddResult(
    int AddedCount,
    int DuplicateCount,
    int InvalidCount,
    int CapacityRejectedCount,
    IReadOnlyList<string> InvalidPaths);
