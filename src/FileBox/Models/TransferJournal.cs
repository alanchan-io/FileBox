namespace FileBox.Models;

public enum TransferJournalPhase
{
    Prepared,
    DestinationBackedUp,
    Transferring,
    Completed,
    CompletedWithBackup,
    Failed,
    Canceled
}

public sealed record TransferJournal
{
    public required Guid Id { get; init; }

    public required string SourcePath { get; init; }

    public required string DestinationFolder { get; init; }

    public required string DestinationPath { get; init; }

    public string? BackupPath { get; init; }

    public string? FailedOutputPath { get; init; }

    public string? PartialOutputPath { get; init; }

    public required TransferJournalPhase Phase { get; init; }

    public required DateTimeOffset UpdatedAt { get; init; }

    public string? Note { get; init; }
}

public sealed record TransferRecoveryCandidate(
    TransferJournal Journal,
    IReadOnlyList<string> BackupArtifacts,
    IReadOnlyList<string> FailedArtifacts,
    IReadOnlyList<string> PartialArtifacts,
    bool EnumerationComplete = true)
{
    public bool BackupExists => BackupArtifacts.Count > 0;

    public bool CanRestore => BackupArtifacts.Count > 0;

    public IReadOnlyList<string> AllArtifacts =>
        BackupArtifacts
            .Concat(FailedArtifacts)
            .Concat(PartialArtifacts)
            .Distinct(StringComparer.OrdinalIgnoreCase)
            .ToArray();
}

public sealed record TransferRecoveryResult(
    TransferJournal Journal,
    bool Restored,
    string? RestoredPath,
    string? FailedOutputPath,
    string? Error);

public sealed record TransferRecoveryScanResult(
    IReadOnlyList<TransferRecoveryCandidate> Candidates,
    int CleanedJournalCount,
    int RetainedUnresolvedJournalCount);
