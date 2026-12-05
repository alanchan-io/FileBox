using FileBox.Models;
using FileBox.Services;

namespace FileBox.Tests;

public sealed class TransferServiceTests
{
    [Fact]
    public async Task CopyMode_LeavesSourceAndCreatesDestination()
    {
        using var directory = new TestDirectory();
        var source = directory.CreateFile("來源.txt", "copy-me");
        var destination = directory.CreateDirectory("目的地");
        var item = CreateItem(source);
        var operation = new DelegateTransferOperation((from, to, _, _) =>
        {
            File.Copy(from, Path.Combine(to, Path.GetFileName(from)));
            return Task.CompletedTask;
        });
        var service = CreateService(operation);

        var batch = await service.TransferAsync(
            [item],
            destination,
            TransferMode.Copy,
            null,
            null,
            CancellationToken.None);

        Assert.True(batch.Results.Single().Success);
        Assert.Equal("copy-me", File.ReadAllText(source));
        Assert.Equal(
            "copy-me",
            File.ReadAllText(Path.Combine(destination, "來源.txt")));
    }

    [Fact]
    public async Task MoveMode_LeavesSourceWhenOperationFails()
    {
        using var directory = new TestDirectory();
        var source = directory.CreateFile("重要.txt", "must-survive");
        var destination = directory.CreateDirectory("目的地");
        var operation = new DelegateTransferOperation(
            (_, _, _, _) => Task.FromException(new IOException("simulated")));
        var service = CreateService(operation);

        var batch = await service.TransferAsync(
            [CreateItem(source)],
            destination,
            TransferMode.Move,
            null,
            null,
            CancellationToken.None);

        Assert.False(batch.Results.Single().Success);
        Assert.True(File.Exists(source));
        Assert.Equal("must-survive", File.ReadAllText(source));
    }

    [Fact]
    public async Task MoveMode_FailsVerificationIfSourceStillExists()
    {
        using var directory = new TestDirectory();
        var source = directory.CreateFile("未真的移動.txt", "source");
        var destination = directory.CreateDirectory("目的地");
        var operation = new DelegateTransferOperation((from, to, _, _) =>
        {
            File.Copy(from, Path.Combine(to, Path.GetFileName(from)));
            return Task.CompletedTask;
        });
        var service = CreateService(operation);

        var batch = await service.TransferAsync(
            [CreateItem(source)],
            destination,
            TransferMode.Move,
            null,
            null,
            CancellationToken.None);

        Assert.False(batch.Results.Single().Success);
        Assert.True(File.Exists(source));
    }

    [Fact]
    public async Task Collision_SkipsWithoutRunningFileOperationOrChangingData()
    {
        using var directory = new TestDirectory();
        var source = directory.CreateFile("同名.txt", "new");
        var destination = directory.CreateDirectory("目的地");
        var existing = Path.Combine(destination, "同名.txt");
        File.WriteAllText(existing, "old");
        var operation = new DelegateTransferOperation(
            (_, _, _, _) => throw new InvalidOperationException("must not run"));
        var conflictCalls = 0;
        var service = CreateService(operation);

        var batch = await service.TransferAsync(
            [CreateItem(source)],
            destination,
            TransferMode.Copy,
            _ =>
            {
                conflictCalls++;
                return Task.FromResult(TransferConflictDecision.Skip);
            },
            null,
            CancellationToken.None);

        Assert.Equal(1, conflictCalls);
        Assert.Equal(0, operation.CallCount);
        Assert.True(batch.Results.Single().Skipped);
        Assert.Equal("new", File.ReadAllText(source));
        Assert.Equal("old", File.ReadAllText(existing));
    }

    [Fact]
    public async Task Collision_CancelStopsBatchWithoutChangingExistingDestination()
    {
        using var directory = new TestDirectory();
        var source = directory.CreateFile("同名.txt", "new");
        var destination = directory.CreateDirectory("目的地");
        var existing = Path.Combine(destination, "同名.txt");
        File.WriteAllText(existing, "old");
        var operation = new DelegateTransferOperation(
            (_, _, _, _) => throw new InvalidOperationException("must not run"));
        var service = CreateService(operation);

        var batch = await service.TransferAsync(
            [CreateItem(source)],
            destination,
            TransferMode.Copy,
            _ => Task.FromResult(TransferConflictDecision.Cancel),
            null,
            CancellationToken.None);

        Assert.True(batch.WasCanceled);
        Assert.Empty(batch.Results);
        Assert.Equal("new", File.ReadAllText(source));
        Assert.Equal("old", File.ReadAllText(existing));
    }

    [Fact]
    public async Task Collision_OverwriteFailureRestoresOriginalDestination()
    {
        using var directory = new TestDirectory();
        var source = directory.CreateFile("同名.txt", "new");
        var destination = directory.CreateDirectory("目的地");
        var existing = Path.Combine(destination, "同名.txt");
        File.WriteAllText(existing, "old");
        var operation = new DelegateTransferOperation(
            (_, _, _, _) => Task.FromException(new IOException("simulated failure")));
        var service = CreateService(operation);

        var batch = await service.TransferAsync(
            [CreateItem(source)],
            destination,
            TransferMode.Copy,
            _ => Task.FromResult(TransferConflictDecision.Overwrite),
            null,
            CancellationToken.None);

        Assert.False(batch.Results.Single().Success);
        Assert.Equal("new", File.ReadAllText(source));
        Assert.Equal("old", File.ReadAllText(existing));
        Assert.Empty(Directory.EnumerateFileSystemEntries(
            destination,
            "*filebox-backup*"));
    }

    [Fact]
    public async Task Collision_OverwriteSuccessReplacesFileAfterExplicitApproval()
    {
        using var directory = new TestDirectory();
        var source = directory.CreateFile("同名.txt", "new");
        var destination = directory.CreateDirectory("目的地");
        var existing = Path.Combine(destination, "同名.txt");
        File.WriteAllText(existing, "old");
        var operation = new DelegateTransferOperation((from, to, _, _) =>
        {
            File.Copy(from, Path.Combine(to, Path.GetFileName(from)), overwrite: true);
            return Task.CompletedTask;
        });
        var service = CreateService(operation);

        var batch = await service.TransferAsync(
            [CreateItem(source)],
            destination,
            TransferMode.Copy,
            _ => Task.FromResult(TransferConflictDecision.Overwrite),
            null,
            CancellationToken.None);

        Assert.True(batch.Results.Single().Success);
        Assert.Equal("new", File.ReadAllText(source));
        Assert.Equal("new", File.ReadAllText(existing));
        Assert.Empty(Directory.EnumerateFileSystemEntries(
            destination,
            "*filebox-backup*"));
    }

    [Fact]
    public async Task Cancellation_StopsBeforeSubsequentItemAndPreservesIt()
    {
        using var directory = new TestDirectory();
        var first = directory.CreateFile("第一個.txt", "1");
        var second = directory.CreateFile("第二個.txt", "2");
        var destination = directory.CreateDirectory("目的地");
        using var cancellation = new CancellationTokenSource();
        var operation = new DelegateTransferOperation((from, to, _, _) =>
        {
            File.Copy(from, Path.Combine(to, Path.GetFileName(from)));
            cancellation.Cancel();
            return Task.CompletedTask;
        });
        var service = CreateService(operation);

        var batch = await service.TransferAsync(
            [CreateItem(first), CreateItem(second)],
            destination,
            TransferMode.Copy,
            null,
            null,
            cancellation.Token);

        Assert.True(batch.WasCanceled);
        Assert.Single(batch.Results);
        Assert.True(File.Exists(second));
        Assert.False(File.Exists(Path.Combine(destination, "第二個.txt")));
    }

    [Fact]
    public async Task PartialOutput_IsMovedAsideAfterFailure()
    {
        using var directory = new TestDirectory();
        var source = directory.CreateFile("來源.txt", "source");
        var destination = directory.CreateDirectory("目的地");
        var operation = new DelegateTransferOperation(async (from, to, _, _) =>
        {
            var partial = Path.Combine(to, Path.GetFileName(from));
            await File.WriteAllTextAsync(partial, "partial");
            throw new IOException("copy failed after writing");
        });
        var service = CreateService(operation);

        var batch = await service.TransferAsync(
            [CreateItem(source)],
            destination,
            TransferMode.Copy,
            null,
            null,
            CancellationToken.None);

        Assert.False(batch.Results.Single().Success);
        Assert.Contains(
            "filebox-partial",
            batch.Results.Single().Error,
            StringComparison.OrdinalIgnoreCase);
        Assert.True(File.Exists(source));
        Assert.False(File.Exists(Path.Combine(destination, "來源.txt")));
        Assert.Single(Directory.EnumerateFileSystemEntries(
            destination,
            "*filebox-partial*"));
    }

    [Fact]
    public async Task CanceledOverwrite_RestoreFailureReportsBackupPath()
    {
        using var directory = new TestDirectory();
        var source = directory.CreateFile("來源.txt", "source");
        var destinationFolder = directory.CreateDirectory("目的地");
        var destination = Path.Combine(destinationFolder, "來源.txt");
        File.WriteAllText(destination, "old");
        var heldOutput = new LockedOutputHolder();
        var operation = new DelegateTransferOperation((_, to, _, _) =>
        {
            var outputPath = Path.Combine(to, "來源.txt");
            File.WriteAllText(outputPath, "partial");
            heldOutput.Stream = new FileStream(
                outputPath,
                FileMode.Open,
                FileAccess.ReadWrite,
                FileShare.Read);
            return Task.FromException(new OperationCanceledException());
        });
        var journalStore = new TransferJournalStore(
            directory.CreateDirectory("journals"));
        var service = new TransferService(
            operation,
            new SilentLogService(),
            journalStore);

        try
        {
            var batch = await service.TransferAsync(
                [CreateItem(source)],
                destinationFolder,
                TransferMode.Copy,
                _ => Task.FromResult(TransferConflictDecision.Overwrite),
                null,
                CancellationToken.None);

            var result = Assert.Single(batch.Results);
            Assert.True(batch.WasCanceled);
            Assert.True(result.WasCanceled);
            Assert.Contains("無法自動還原", result.Error);
            Assert.Contains(
                "filebox-backup",
                result.Error,
                StringComparison.OrdinalIgnoreCase);
            Assert.True(File.Exists(source));
            Assert.Single(journalStore.LoadPending());
            var backup = Assert.Single(Directory.EnumerateFileSystemEntries(
                destinationFolder,
                "*filebox-backup*"));
            Assert.Equal("old", File.ReadAllText(backup));
        }
        finally
        {
            heldOutput.Stream?.Dispose();
        }

        Assert.Equal("partial", File.ReadAllText(destination));
    }

    [Fact]
    public async Task CanceledRestoreFailure_ReportsFailedOutputPathOnce()
    {
        using var directory = new TestDirectory();
        var source = directory.CreateFile("來源.txt", "source");
        var destinationFolder = directory.CreateDirectory("目的地");
        var destination = Path.Combine(destinationFolder, "來源.txt");
        File.WriteAllText(destination, "old");
        var heldBackup = new LockedOutputHolder();
        var operation = new DelegateTransferOperation((_, to, _, _) =>
        {
            var outputPath = Path.Combine(to, "來源.txt");
            File.WriteAllText(outputPath, "new");
            var backupPath = Directory.EnumerateFileSystemEntries(
                to,
                "*filebox-backup*").Single();
            heldBackup.Stream = new FileStream(
                backupPath,
                FileMode.Open,
                FileAccess.ReadWrite,
                FileShare.Read);
            return Task.FromException(new OperationCanceledException());
        });
        var service = CreateService(operation);

        TransferResult result;
        try
        {
            var batch = await service.TransferAsync(
                [CreateItem(source)],
                destinationFolder,
                TransferMode.Copy,
                _ => Task.FromResult(TransferConflictDecision.Overwrite),
                null,
                CancellationToken.None);
            result = Assert.Single(batch.Results);
        }
        finally
        {
            heldBackup.Stream?.Dispose();
        }

        Assert.True(result.WasCanceled);
        var failedPath = Assert.Single(Directory.EnumerateFileSystemEntries(
            destinationFolder,
            "*filebox-failed*"));
        Assert.Equal(
            1,
            CountOccurrences(result.Error!, failedPath));
    }

    private static TransferService CreateService(IFileTransferOperation operation)
    {
        return new TransferService(operation, new SilentLogService());
    }

    private static ShelfItem CreateItem(string path)
    {
        return new ShelfItem
        {
            FullPath = path,
            IsDirectory = Directory.Exists(path)
        };
    }

    private sealed class DelegateTransferOperation : IFileTransferOperation
    {
        private readonly Func<string, string, TransferMode, CancellationToken, Task> _action;

        public DelegateTransferOperation(
            Func<string, string, TransferMode, CancellationToken, Task> action)
        {
            _action = action;
        }

        public int CallCount { get; private set; }

        public Task ExecuteAsync(
            string sourcePath,
            string destinationFolder,
            TransferMode mode,
            CancellationToken cancellationToken)
        {
            CallCount++;
            return _action(sourcePath, destinationFolder, mode, cancellationToken);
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

    private sealed class LockedOutputHolder
    {
        public FileStream? Stream { get; set; }
    }

    private static int CountOccurrences(string value, string search)
    {
        var count = 0;
        var index = 0;
        while ((index = value.IndexOf(
                   search,
                   index,
                   StringComparison.OrdinalIgnoreCase)) >= 0)
        {
            count++;
            index += search.Length;
        }

        return count;
    }
}
