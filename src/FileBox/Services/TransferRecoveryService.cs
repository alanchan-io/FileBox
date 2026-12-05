using FileBox.Models;

namespace FileBox.Services;

public sealed class TransferRecoveryService
{
    private readonly ITransferJournalStore _journalStore;
    private readonly Func<string, IReadOnlyList<string>> _artifactEnumerator;

    public TransferRecoveryService(
        ITransferJournalStore journalStore,
        Func<string, IReadOnlyList<string>>? artifactEnumerator = null)
    {
        _journalStore = journalStore;
        _artifactEnumerator = artifactEnumerator ?? EnumerateArtifacts;
    }

    public IReadOnlyList<TransferRecoveryCandidate> Discover()
    {
        return Scan().Candidates;
    }

    public TransferRecoveryScanResult Scan()
    {
        var candidates = new List<TransferRecoveryCandidate>();
        var cleaned = 0;
        var retained = 0;
        foreach (var journal in _journalStore.LoadPending())
        {
            var discovery = DiscoverCandidate(journal);
            var candidate = discovery.Candidate;
            if (candidate.BackupExists ||
                candidate.FailedArtifacts.Count > 0 ||
                candidate.PartialArtifacts.Count > 0)
            {
                candidates.Add(candidate);
            }
            else if (!discovery.EnumerationComplete)
            {
                retained++;
            }
            else if (CanSafelyDiscardStaleJournal(journal))
            {
                // A crash before the destination changed leaves only a stale journal.
                if (TryDeleteJournal(journal.Id))
                {
                    cleaned++;
                }
                else
                {
                    retained++;
                }
            }
            else
            {
                retained++;
            }
        }

        return new TransferRecoveryScanResult(
            candidates,
            cleaned,
            retained);
    }

    private static bool CanSafelyDiscardStaleJournal(TransferJournal journal)
    {
        try
        {
            var directory = Path.GetDirectoryName(journal.DestinationPath);
            if (string.IsNullOrWhiteSpace(directory) ||
                !Directory.Exists(directory))
            {
                return false;
            }

            return journal.Phase switch
            {
                TransferJournalPhase.Prepared =>
                    TransferFileSystem.PathExists(journal.DestinationPath),
                TransferJournalPhase.Completed or
                TransferJournalPhase.CompletedWithBackup or
                TransferJournalPhase.Failed or
                TransferJournalPhase.Canceled => true,
                _ => false
            };
        }
        catch (Exception ex) when (
            ex is IOException or UnauthorizedAccessException or
            ArgumentException or NotSupportedException or PathTooLongException)
        {
            return false;
        }
    }

    public TransferRecoveryResult Restore(TransferRecoveryCandidate candidate)
    {
        var journal = candidate.Journal;
        var backupPath = FindRestorableBackup(candidate);
        if (backupPath is null)
        {
            return new TransferRecoveryResult(
                journal,
                Restored: false,
                RestoredPath: null,
                FailedOutputPath: null,
                Error: "找不到可還原的備份，未變更任何項目。");
        }

        string? failedOutputPath = null;
        try
        {
            if (TransferFileSystem.PathExists(journal.DestinationPath))
            {
                failedOutputPath = TransferFileSystem.CreateRecoveryPath(
                    journal.DestinationPath,
                    "failed");
                TransferFileSystem.MovePath(
                    journal.DestinationPath,
                    failedOutputPath);
            }

            TransferFileSystem.MovePath(
                backupPath,
                journal.DestinationPath);
            if (failedOutputPath is not null)
            {
                try
                {
                    _journalStore.Update(journal with
                    {
                        BackupPath = null,
                        FailedOutputPath = failedOutputPath,
                        Phase = TransferJournalPhase.Failed,
                        UpdatedAt = DateTimeOffset.Now,
                        Note = "備份已還原；目前目的地內容保留為失敗輸出。"
                    });
                }
                catch (Exception updateException)
                {
                    return new TransferRecoveryResult(
                        journal,
                        Restored: true,
                        RestoredPath: journal.DestinationPath,
                        FailedOutputPath: failedOutputPath,
                        Error: $"備份已還原，但無法更新復原 journal：{GetFriendlyError(updateException)}");
                }
            }
            else
            {
                _ = TryDeleteJournal(journal.Id);
            }
            return new TransferRecoveryResult(
                journal,
                Restored: true,
                RestoredPath: journal.DestinationPath,
                FailedOutputPath: failedOutputPath,
                Error: null);
        }
        catch (Exception ex)
        {
            var preservedFailedOutput =
                failedOutputPath is not null &&
                TransferFileSystem.PathExists(failedOutputPath)
                    ? failedOutputPath
                    : null;
            var error =
                $"無法還原備份；備份路徑：{backupPath}" +
                (preservedFailedOutput is null
                    ? string.Empty
                    : $"；目前目的地另存於：{preservedFailedOutput}") +
                $"；原因：{GetFriendlyError(ex)}";
            return new TransferRecoveryResult(
                journal,
                Restored: false,
                RestoredPath: null,
                FailedOutputPath: preservedFailedOutput,
                Error: error);
        }
    }

    public void AcknowledgeKeep(IEnumerable<TransferRecoveryCandidate> candidates)
    {
        foreach (var candidate in candidates)
        {
            TryDeleteJournal(candidate.Journal.Id);
        }
    }

    private CandidateDiscovery DiscoverCandidate(TransferJournal journal)
    {
        var backupArtifacts = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
        var failedArtifacts = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
        var partialArtifacts = new HashSet<string>(StringComparer.OrdinalIgnoreCase);

        AddIfValid(backupArtifacts, journal.BackupPath, journal.DestinationPath);
        AddIfValid(failedArtifacts, journal.FailedOutputPath, journal.DestinationPath);
        AddIfValid(partialArtifacts, journal.PartialOutputPath, journal.DestinationPath);

        var enumerationComplete = true;
        var directory = Path.GetDirectoryName(journal.DestinationPath);
        if (!string.IsNullOrWhiteSpace(directory) && Directory.Exists(directory))
        {
            try
            {
                foreach (var path in _artifactEnumerator(directory))
                {
                    if (!TransferFileSystem.IsArtifactPath(path, journal.DestinationPath))
                    {
                        continue;
                    }

                    if (Path.GetFileName(path).Contains(
                            TransferFileSystem.BackupMarker,
                            StringComparison.OrdinalIgnoreCase))
                    {
                        backupArtifacts.Add(path);
                    }
                    else if (Path.GetFileName(path).Contains(
                                 TransferFileSystem.FailedMarker,
                                 StringComparison.OrdinalIgnoreCase))
                    {
                        failedArtifacts.Add(path);
                    }
                    else if (Path.GetFileName(path).Contains(
                                 TransferFileSystem.PartialMarker,
                                 StringComparison.OrdinalIgnoreCase))
                    {
                        partialArtifacts.Add(path);
                    }
                }
            }
            catch (Exception ex) when (
                ex is IOException or UnauthorizedAccessException or
                DirectoryNotFoundException or System.Security.SecurityException)
            {
                // The explicitly journaled paths above remain available.
                enumerationComplete = false;
            }
        }

        return new CandidateDiscovery(
            new TransferRecoveryCandidate(
                journal,
                backupArtifacts.ToArray(),
                failedArtifacts.ToArray(),
                partialArtifacts.ToArray(),
                enumerationComplete),
            enumerationComplete);
    }

    private static IReadOnlyList<string> EnumerateArtifacts(string directory)
    {
        return Directory.EnumerateFileSystemEntries(
                directory,
                "*filebox-*",
                SearchOption.TopDirectoryOnly)
            .ToArray();
    }

    private static string? FindRestorableBackup(
        TransferRecoveryCandidate candidate)
    {
        var journalPath = candidate.Journal.BackupPath;
        if (!string.IsNullOrWhiteSpace(journalPath) &&
            TransferFileSystem.IsArtifactPath(
                journalPath,
                candidate.Journal.DestinationPath) &&
            TransferFileSystem.PathExists(journalPath))
        {
            return journalPath;
        }

        return candidate.BackupArtifacts
            .Where(path => TransferFileSystem.IsArtifactPath(
                path,
                candidate.Journal.DestinationPath))
            .Where(TransferFileSystem.PathExists)
            .OrderByDescending(GetLastWriteTimeUtc)
            .FirstOrDefault();
    }

    private static DateTime GetLastWriteTimeUtc(string path)
    {
        try
        {
            return Directory.Exists(path)
                ? Directory.GetLastWriteTimeUtc(path)
                : File.GetLastWriteTimeUtc(path);
        }
        catch (Exception)
        {
            return DateTime.MinValue;
        }
    }

    private static void AddIfValid(
        HashSet<string> destination,
        string? path,
        string destinationPath)
    {
        if (!string.IsNullOrWhiteSpace(path) &&
            TransferFileSystem.IsArtifactPath(path, destinationPath) &&
            TransferFileSystem.PathExists(path))
        {
            destination.Add(path);
        }
    }

    private bool TryDeleteJournal(Guid journalId)
    {
        try
        {
            _journalStore.Delete(journalId);
            return true;
        }
        catch (Exception)
        {
            // The recovery result still reports the preserved artifact paths.
            return false;
        }
    }

    private sealed record CandidateDiscovery(
        TransferRecoveryCandidate Candidate,
        bool EnumerationComplete);

    private static string GetFriendlyError(Exception exception)
    {
        return exception switch
        {
            UnauthorizedAccessException => "存取遭拒",
            DirectoryNotFoundException => "找不到資料夾",
            PathTooLongException => "路徑太長",
            IOException => "檔案正在使用中或無法移動",
            _ => "檔案系統作業失敗"
        };
    }
}
