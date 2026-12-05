namespace FileBox.Models;

public sealed class TransferBatchResult
{
    public required IReadOnlyList<TransferResult> Results { get; init; }

    public bool WasCanceled { get; init; }

    public int SuccessCount => Results.Count(result => result.Success);

    public int FailureCount => Results.Count(
        result => !result.Success && !result.Skipped && !result.WasCanceled);

    public int SkippedCount => Results.Count(result => result.Skipped);

    public int CanceledCount => Results.Count(result => result.WasCanceled);
}
