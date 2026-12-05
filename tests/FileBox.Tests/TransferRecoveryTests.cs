using FileBox.Models;
using FileBox.Services;

namespace FileBox.Tests;

public sealed class TransferRecoveryTests
{
    [Fact]
    public void InterruptedOverwrite_RestoresBackupAndClearsJournal()
    {
        using var directory = new TestDirectory();
        var journalStore = new TransferJournalStore(
            directory.CreateDirectory("journals"));
        var recovery = new TransferRecoveryService(journalStore);
        var destination = directory.CreateFile("目的地/同名.txt", "old");
        var backup = TransferFileSystem.CreateBackupPath(destination);
        var journal = new TransferJournal
        {
            Id = Guid.NewGuid(),
            SourcePath = directory.CreateFile("來源/同名.txt", "new"),
            DestinationFolder = Path.GetDirectoryName(destination)!,
            DestinationPath = destination,
            BackupPath = backup,
            Phase = TransferJournalPhase.Prepared,
            UpdatedAt = DateTimeOffset.Now
        };
        _ = journalStore.Create(journal);
        TransferFileSystem.MovePath(destination, backup);
        journalStore.Update(journal with
        {
            Phase = TransferJournalPhase.Transferring,
            UpdatedAt = DateTimeOffset.Now
        });

        var candidate = Assert.Single(recovery.Discover());
        var result = recovery.Restore(candidate);

        Assert.True(result.Restored);
        Assert.Equal("old", File.ReadAllText(destination));
        Assert.False(TransferFileSystem.PathExists(backup));
        Assert.Empty(journalStore.LoadPending());
    }

    [Fact]
    public void KeepChoice_LeavesArtifactsAndRemovesOnlyJournal()
    {
        using var directory = new TestDirectory();
        var journalStore = new TransferJournalStore(
            directory.CreateDirectory("journals"));
        var recovery = new TransferRecoveryService(journalStore);
        var destination = directory.CreateFile("目的地/檔案.txt", "current");
        var partial = directory.CreateFile(
            "目的地/.檔案.txt.filebox-partial-test",
            "partial");
        var journal = new TransferJournal
        {
            Id = Guid.NewGuid(),
            SourcePath = directory.CreateFile("來源/檔案.txt"),
            DestinationFolder = Path.GetDirectoryName(destination)!,
            DestinationPath = destination,
            PartialOutputPath = partial,
            Phase = TransferJournalPhase.Failed,
            UpdatedAt = DateTimeOffset.Now
        };
        _ = journalStore.Create(journal);

        var candidate = Assert.Single(recovery.Discover());
        recovery.AcknowledgeKeep([candidate]);

        Assert.True(File.Exists(partial));
        Assert.True(File.Exists(destination));
        Assert.Empty(journalStore.LoadPending());
    }

    [Fact]
    public async Task TransferService_WritesJournalBeforeMovingDestination()
    {
        using var directory = new TestDirectory();
        var source = directory.CreateFile("來源.txt", "new");
        var destinationPath = directory.CreateFile("目的地/來源.txt", "old");
        var destinationFolder = Path.GetDirectoryName(destinationPath)!;
        var journaling = new ObservingJournalStore();
        var operation = new CopyOperation();
        var service = new TransferService(
            operation,
            new SilentLogService(),
            journaling);

        var batch = await service.TransferAsync(
            [
                new ShelfItem
                {
                    FullPath = source,
                    IsDirectory = false
                }
            ],
            destinationFolder,
            TransferMode.Copy,
            _ => Task.FromResult(TransferConflictDecision.Overwrite),
            null,
            CancellationToken.None);

        Assert.True(batch.Results.Single().Success);
        Assert.True(journaling.CreateSawOriginalDestination);
        Assert.False(journaling.CreateSawBackup);
        Assert.Equal(1, journaling.DeleteCount);
    }

    [Fact]
    public async Task TransferFailureWithoutArtifacts_ClearsJournal()
    {
        using var directory = new TestDirectory();
        var source = directory.CreateFile("來源.txt", "content");
        var destination = directory.CreateDirectory("目的地");
        var journalStore = new TransferJournalStore(
            directory.CreateDirectory("journals"));
        var service = new TransferService(
            new FailingOperation(),
            new SilentLogService(),
            journalStore);

        var batch = await service.TransferAsync(
            [
                new ShelfItem
                {
                    FullPath = source,
                    IsDirectory = false
                }
            ],
            destination,
            TransferMode.Copy,
            null,
            null,
            CancellationToken.None);

        Assert.False(batch.Results.Single().Success);
        Assert.Empty(journalStore.LoadPending());
        Assert.Empty(Directory.EnumerateFileSystemEntries(
            destination,
            "*filebox-*"));
    }

    [Fact]
    public void TerminalJournalsWithoutArtifacts_AreCleanedAndReported()
    {
        using var directory = new TestDirectory();
        var journalDirectory = directory.CreateDirectory("journals");
        var journalStore = new TransferJournalStore(journalDirectory);
        var destinationFolder = directory.CreateDirectory("目的地");
        var phases = new[]
        {
            TransferJournalPhase.Completed,
            TransferJournalPhase.CompletedWithBackup,
            TransferJournalPhase.Failed,
            TransferJournalPhase.Canceled
        };
        foreach (var phase in phases)
        {
            _ = journalStore.Create(new TransferJournal
            {
                Id = Guid.NewGuid(),
                SourcePath = directory.CreateFile($"{phase}-來源.txt"),
                DestinationFolder = destinationFolder,
                DestinationPath = Path.Combine(destinationFolder, $"{phase}.txt"),
                Phase = phase,
                UpdatedAt = DateTimeOffset.Now
            });
        }

        var scan = new TransferRecoveryService(journalStore).Scan();

        Assert.Empty(scan.Candidates);
        Assert.Equal(phases.Length, scan.CleanedJournalCount);
        Assert.Empty(journalStore.LoadPending());
    }

    [Fact]
    public void InProgressJournalWithoutArtifacts_IsRetainedForRetry()
    {
        using var directory = new TestDirectory();
        var journalStore = new TransferJournalStore(
            directory.CreateDirectory("journals"));
        var destinationFolder = directory.CreateDirectory("目的地");
        _ = journalStore.Create(new TransferJournal
        {
            Id = Guid.NewGuid(),
            SourcePath = directory.CreateFile("來源.txt"),
            DestinationFolder = destinationFolder,
            DestinationPath = Path.Combine(destinationFolder, "目標.txt"),
            Phase = TransferJournalPhase.Transferring,
            UpdatedAt = DateTimeOffset.Now
        });

        var scan = new TransferRecoveryService(journalStore).Scan();

        Assert.Empty(scan.Candidates);
        Assert.Equal(0, scan.CleanedJournalCount);
        Assert.Equal(1, scan.RetainedUnresolvedJournalCount);
        Assert.Single(journalStore.LoadPending());
    }

    [Fact]
    public void EnumerationFailure_RetainsTerminalJournal()
    {
        using var directory = new TestDirectory();
        var journalStore = new TransferJournalStore(
            directory.CreateDirectory("journals"));
        var destinationFolder = directory.CreateDirectory("目的地");
        _ = journalStore.Create(new TransferJournal
        {
            Id = Guid.NewGuid(),
            SourcePath = directory.CreateFile("來源.txt"),
            DestinationFolder = destinationFolder,
            DestinationPath = Path.Combine(destinationFolder, "目標.txt"),
            Phase = TransferJournalPhase.Failed,
            UpdatedAt = DateTimeOffset.Now
        });
        var recovery = new TransferRecoveryService(
            journalStore,
            _ => throw new IOException("simulated enumeration failure"));

        var scan = recovery.Scan();

        Assert.Empty(scan.Candidates);
        Assert.Equal(0, scan.CleanedJournalCount);
        Assert.Equal(1, scan.RetainedUnresolvedJournalCount);
        Assert.Single(journalStore.LoadPending());
    }

    [Fact]
    public void OrphanBackup_IsRestorableFromScannedArtifacts()
    {
        using var directory = new TestDirectory();
        var journalStore = new TransferJournalStore(
            directory.CreateDirectory("journals"));
        var destinationFolder = directory.CreateDirectory("目的地");
        var destinationPath = Path.Combine(destinationFolder, "orphan.txt");
        var backupPath = Path.Combine(
            destinationFolder,
            ".orphan.txt.filebox-backup-orphan");
        File.WriteAllText(backupPath, "restored");
        _ = journalStore.Create(new TransferJournal
        {
            Id = Guid.NewGuid(),
            SourcePath = directory.CreateFile("來源.txt"),
            DestinationFolder = destinationFolder,
            DestinationPath = destinationPath,
            BackupPath = null,
            Phase = TransferJournalPhase.Transferring,
            UpdatedAt = DateTimeOffset.Now
        });
        var recovery = new TransferRecoveryService(journalStore);

        var candidate = Assert.Single(recovery.Discover());
        Assert.True(candidate.CanRestore);
        Assert.Contains(backupPath, candidate.BackupArtifacts);
        var result = recovery.Restore(candidate);

        Assert.True(result.Restored);
        Assert.Equal("restored", File.ReadAllText(destinationPath));
        Assert.False(File.Exists(backupPath));
        Assert.Empty(journalStore.LoadPending());
    }

    private sealed class ObservingJournalStore : ITransferJournalStore
    {
        public bool CreateSawOriginalDestination { get; private set; }

        public bool CreateSawBackup { get; private set; }

        public int DeleteCount { get; private set; }

        public TransferJournal Create(TransferJournal journal)
        {
            CreateSawOriginalDestination = File.Exists(journal.DestinationPath);
            CreateSawBackup = journal.BackupPath is not null &&
                              TransferFileSystem.PathExists(journal.BackupPath);
            return journal;
        }

        public void Update(TransferJournal journal)
        {
        }

        public void Delete(Guid id)
        {
            DeleteCount++;
        }

        public IReadOnlyList<TransferJournal> LoadPending() => [];
    }

    private sealed class CopyOperation : IFileTransferOperation
    {
        public Task ExecuteAsync(
            string sourcePath,
            string destinationFolder,
            TransferMode mode,
            CancellationToken cancellationToken)
        {
            File.Copy(
                sourcePath,
                Path.Combine(destinationFolder, Path.GetFileName(sourcePath)),
                overwrite: true);
            return Task.CompletedTask;
        }
    }

    private sealed class FailingOperation : IFileTransferOperation
    {
        public Task ExecuteAsync(
            string sourcePath,
            string destinationFolder,
            TransferMode mode,
            CancellationToken cancellationToken)
        {
            return Task.FromException(new IOException("simulated"));
        }
    }

    private sealed class SilentLogService : ILogService
    {
        public string LogPath => string.Empty;

        public void Info(string message)
        {
        }

        public void Error(string context, Exception exception)
        {
        }
    }
}
