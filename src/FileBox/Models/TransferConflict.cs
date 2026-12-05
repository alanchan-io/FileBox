namespace FileBox.Models;

public sealed record TransferConflict(
    ShelfItem Item,
    string SourcePath,
    string DestinationPath);

public enum TransferConflictDecisionKind
{
    Overwrite,
    Skip,
    Cancel
}

public sealed record TransferConflictDecision(TransferConflictDecisionKind Kind)
{
    public static TransferConflictDecision Overwrite { get; } =
        new(TransferConflictDecisionKind.Overwrite);

    public static TransferConflictDecision Skip { get; } =
        new(TransferConflictDecisionKind.Skip);

    public static TransferConflictDecision Cancel { get; } =
        new(TransferConflictDecisionKind.Cancel);
}
