using System.Runtime.InteropServices;
using FileBox.Models;

namespace FileBox.Services;

public sealed class TransferService : ITransferService
{
    private const int ErrorCancelledHResult = unchecked((int)0x800704C7);
    private readonly IFileTransferOperation _operation;
    private readonly ILogService _log;
    private readonly ITransferJournalStore _journalStore;

    public TransferService(
        IFileTransferOperation operation,
        ILogService log,
        ITransferJournalStore? journalStore = null)
    {
        _operation = operation;
        _log = log;
        _journalStore = journalStore ?? NullTransferJournalStore.Instance;
    }

    public async Task<TransferBatchResult> TransferAsync(
        IReadOnlyList<ShelfItem> items,
        string destinationFolder,
        TransferMode mode,
        Func<TransferConflict, Task<TransferConflictDecision>>? resolveConflict,
        IProgress<TransferProgress>? progress,
        CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(items);

        var results = new List<TransferResult>(items.Count);
        var wasCanceled = false;

        for (var index = 0; index < items.Count; index++)
        {
            var item = items[index];
            if (cancellationToken.IsCancellationRequested)
            {
                wasCanceled = true;
                break;
            }

            var displayName = GetDisplayName(item.FullPath);
            progress?.Report(new TransferProgress(
                index,
                items.Count,
                displayName,
                mode == TransferMode.Copy ? "正在複製…" : "正在移動…"));

            TransferPathDecision decision;
            try
            {
                decision = await Task.Run(
                    () => TransferPathRules.Evaluate(item.FullPath, destinationFolder),
                    cancellationToken);
            }
            catch (OperationCanceledException)
            {
                wasCanceled = true;
                break;
            }
            catch (Exception ex)
            {
                _log.Error("檢查傳送路徑", ex);
                results.Add(new TransferResult
                {
                    Item = item,
                    Success = false,
                    Error = "無法檢查來源與目的地路徑。"
                });
                continue;
            }

            if (decision.State == TransferPathState.SourceMissing)
            {
                results.Add(new TransferResult
                {
                    Item = item,
                    Success = false,
                    Error = "找不到來源；此項目已保留在暫存架。"
                });
                continue;
            }

            if (!decision.IsReady)
            {
                results.Add(new TransferResult
                {
                    Item = item,
                    Success = false,
                    Error = decision.Message ?? "無法傳送此項目。"
                });
                continue;
            }

            if (decision.State == TransferPathState.SamePath)
            {
                results.Add(new TransferResult
                {
                    Item = item,
                    Success = false,
                    Skipped = true,
                    Error = decision.Message
                });
                continue;
            }

            if (decision.State == TransferPathState.DestinationExists)
            {
                TransferConflictDecision conflictDecision;
                try
                {
                    conflictDecision = resolveConflict is null
                        ? TransferConflictDecision.Skip
                        : await resolveConflict(new TransferConflict(
                            item,
                            decision.SourcePath!,
                            decision.DestinationPath!));
                }
                catch (Exception ex)
                {
                    _log.Error("確認目的地衝突", ex);
                    conflictDecision = TransferConflictDecision.Cancel;
                }

                if (conflictDecision.Kind == TransferConflictDecisionKind.Cancel)
                {
                    wasCanceled = true;
                    break;
                }

                if (conflictDecision.Kind == TransferConflictDecisionKind.Skip)
                {
                    results.Add(new TransferResult
                    {
                        Item = item,
                        Success = false,
                        Skipped = true,
                        DestinationPath = decision.DestinationPath,
                        Error = "目的地已有同名項目，已略過。"
                    });
                    continue;
                }
            }

            var result = await TransferOneAsync(
                item,
                destinationFolder,
                mode,
                decision,
                progress,
                index,
                items.Count,
                cancellationToken);
            results.Add(result);

            if (result.WasCanceled)
            {
                wasCanceled = true;
                break;
            }
        }

        progress?.Report(new TransferProgress(
            results.Count,
            items.Count,
            string.Empty,
            wasCanceled ? "操作已取消" : "已完成"));

        return new TransferBatchResult
        {
            Results = results,
            WasCanceled = wasCanceled
        };
    }

    private async Task<TransferResult> TransferOneAsync(
        ShelfItem item,
        string destinationFolder,
        TransferMode mode,
        TransferPathDecision decision,
        IProgress<TransferProgress>? progress,
        int index,
        int total,
        CancellationToken cancellationToken)
    {
        var destinationPath = decision.DestinationPath!;
        var destinationExisted = decision.State == TransferPathState.DestinationExists;
        TransferJournal? journal = null;
        string? backupPath = null;

        try
        {
            backupPath = destinationExisted
                ? await Task.Run(
                    () => TransferFileSystem.CreateBackupPath(destinationPath),
                    cancellationToken)
                : null;
            journal = await CreateJournalAsync(
                item,
                destinationFolder,
                destinationPath,
                backupPath,
                cancellationToken);

            if (destinationExisted)
            {
                await Task.Run(
                    () => TransferFileSystem.MovePath(destinationPath, backupPath!),
                    cancellationToken);
                journal = await UpdateJournalPhaseAsync(
                    journal,
                    TransferJournalPhase.DestinationBackedUp,
                    note: "原目的地已先備份。");
            }

            journal = await UpdateJournalPhaseAsync(
                journal,
                TransferJournalPhase.Transferring,
                note: "Shell 檔案作業進行中。");

            try
            {
                await _operation.ExecuteAsync(
                    decision.SourcePath!,
                    destinationFolder,
                    mode,
                    cancellationToken);
            }
            catch (Exception ex) when (IsUserCancellation(ex))
            {
                return await CreateFailureResultAsync(
                    item,
                    destinationPath,
                    destinationExisted,
                    backupPath,
                    journal,
                    ex,
                    canceled: true);
            }

            var verification = await Task.Run(
                () => (
                    DestinationExists: TransferFileSystem.PathExists(destinationPath),
                    SourceStillExists: TransferFileSystem.PathExists(decision.SourcePath!)),
                cancellationToken);

            if (!verification.DestinationExists)
            {
                throw new IOException("Shell 未回報錯誤，但目的地項目不存在。");
            }

            if (mode == TransferMode.Move && verification.SourceStillExists)
            {
                throw new IOException("Shell 未完成移動，來源仍然存在。");
            }

            string? warning = null;
            if (backupPath is not null)
            {
                try
                {
                    await Task.Run(
                        () => TransferFileSystem.DeletePath(backupPath),
                        CancellationToken.None);
                    journal = await UpdateJournalPhaseAsync(
                        journal,
                        TransferJournalPhase.Completed,
                        note: "傳送成功，備份已清除。");
                }
                catch (Exception ex)
                {
                    _log.Error("移除覆寫備份", ex);
                    warning = $"原本的同名項目備份保留於：{backupPath}";
                    journal = await UpdateJournalPhaseAsync(
                        journal with { BackupPath = backupPath },
                        TransferJournalPhase.CompletedWithBackup,
                        note: warning);
                }
            }
            else
            {
                journal = await UpdateJournalPhaseAsync(
                    journal,
                    TransferJournalPhase.Completed,
                    note: "傳送成功。");
            }

            if (backupPath is null ||
                !await PathExistsAsync(backupPath))
            {
                var deleteError = await TryDeleteJournalAsync(journal.Id);
                if (deleteError is not null)
                {
                    _log.Error(
                        "清除傳送 journal",
                        new IOException(deleteError));
                }
            }

            progress?.Report(new TransferProgress(
                index + 1,
                total,
                GetDisplayName(item.FullPath),
                mode == TransferMode.Copy ? "複製成功" : "移動成功"));

            return new TransferResult
            {
                Item = item,
                Success = true,
                DestinationPath = destinationPath,
                Error = warning
            };
        }
        catch (Exception ex)
        {
            return await CreateFailureResultAsync(
                item,
                destinationPath,
                destinationExisted,
                backupPath,
                journal,
                ex,
                canceled: IsUserCancellation(ex));
        }
    }

    private async Task<TransferResult> CreateFailureResultAsync(
        ShelfItem item,
        string destinationPath,
        bool destinationExisted,
        string? backupPath,
        TransferJournal? journal,
        Exception exception,
        bool canceled)
    {
        if (!canceled)
        {
            _log.Error("傳送項目", exception);
        }

        string? rollbackMessage = null;
        string? failedOutputPath = null;
        var failedOutputReported = false;
        string? partialOutputPath = null;
        var backupRemains = false;

        try
        {
            if (backupPath is not null &&
                await PathExistsAsync(backupPath))
            {
                var restore = await Task.Run(
                    () => RestoreBackup(destinationPath, backupPath));
                failedOutputPath = restore.FailedOutputPath;
                if (restore.Success)
                {
                    rollbackMessage = "原本的同名目的地項目已還原。";
                }
                else
                {
                    rollbackMessage = restore.Error;
                    failedOutputReported =
                        failedOutputPath is not null &&
                        restore.Error?.Contains(
                            failedOutputPath,
                            StringComparison.OrdinalIgnoreCase) == true;
                }

                backupRemains = await PathExistsAsync(backupPath);
            }
            else if (!destinationExisted &&
                     await PathExistsAsync(destinationPath))
            {
                try
                {
                    partialOutputPath = await Task.Run(
                        () => QuarantinePartialOutput(destinationPath));
                    rollbackMessage =
                        $"未完成的目的地內容保留於：{partialOutputPath}";
                }
                catch (Exception moveEx)
                {
                    _log.Error("保留未完成輸出", moveEx);
                    rollbackMessage =
                        $"未完成的目的地內容未能移出原位置：{destinationPath}";
                    partialOutputPath = destinationPath;
                }
            }
        }
        catch (Exception cleanupException)
        {
            _log.Error("傳送失敗後清理", cleanupException);
            rollbackMessage =
                $"傳送失敗後無法完成清理；備份路徑：{backupPath ?? "無"}";
            backupRemains = backupPath is not null &&
                            await PathExistsAsync(backupPath);
        }

        var errorParts = new List<string>
        {
            canceled ? "操作已取消。" : GetFriendlyError(exception)
        };
        if (!string.IsNullOrWhiteSpace(rollbackMessage))
        {
            errorParts.Add(rollbackMessage);
        }

        if (failedOutputPath is not null && !failedOutputReported)
        {
            errorParts.Add($"目前目的地內容另存於：{failedOutputPath}");
        }

        if (partialOutputPath is not null &&
            !string.Equals(partialOutputPath, destinationPath, StringComparison.OrdinalIgnoreCase))
        {
            errorParts.Add($"未完成輸出保留於：{partialOutputPath}");
        }

        if (backupRemains && backupPath is not null)
        {
            errorParts.Add($"原目的地備份保留於：{backupPath}");
        }

        var error = string.Join(" ", errorParts.Distinct(StringComparer.Ordinal));
        if (journal is not null)
        {
            var updateError = await TryUpdateJournalAsync(journal with
            {
                Phase = canceled
                    ? TransferJournalPhase.Canceled
                    : TransferJournalPhase.Failed,
                BackupPath = backupRemains ? backupPath : null,
                FailedOutputPath = failedOutputPath,
                PartialOutputPath = partialOutputPath,
                Note = error
            });
            if (updateError is not null)
            {
                error += $" 無法更新復原 journal：{updateError}";
            }

            if (!backupRemains &&
                failedOutputPath is null &&
                (partialOutputPath is null ||
                 !await PathExistsAsync(partialOutputPath)))
            {
                var deleteError = await TryDeleteJournalAsync(journal.Id);
                if (deleteError is not null)
                {
                    error += $" 無法清除復原 journal：{deleteError}";
                }
            }
        }

        return new TransferResult
        {
            Item = item,
            Success = false,
            WasCanceled = canceled,
            DestinationPath = destinationPath,
            Error = error
        };
    }

    private static BackupRestoreOutcome RestoreBackup(
        string destinationPath,
        string backupPath)
    {
        string? failedOutputPath = null;
        try
        {
            if (TransferFileSystem.PathExists(destinationPath))
            {
                failedOutputPath = TransferFileSystem.CreateRecoveryPath(
                    destinationPath,
                    "failed");
                TransferFileSystem.MovePath(destinationPath, failedOutputPath);
            }

            TransferFileSystem.MovePath(backupPath, destinationPath);
            return new BackupRestoreOutcome(
                Success: true,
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
            var details =
                $"無法自動還原原本的同名項目；備份保留於：{backupPath}" +
                $"；原因：{GetFriendlyError(ex)}";
            return new BackupRestoreOutcome(
                Success: false,
                FailedOutputPath: preservedFailedOutput,
                Error: details);
        }
    }

    private static string QuarantinePartialOutput(string destinationPath)
    {
        var partialPath = TransferFileSystem.CreateRecoveryPath(
            destinationPath,
            "partial");
        TransferFileSystem.MovePath(destinationPath, partialPath);
        return partialPath;
    }

    private async Task<TransferJournal> CreateJournalAsync(
        ShelfItem item,
        string destinationFolder,
        string destinationPath,
        string? backupPath,
        CancellationToken cancellationToken)
    {
        var journal = new TransferJournal
        {
            Id = Guid.NewGuid(),
            SourcePath = item.FullPath,
            DestinationFolder = destinationFolder,
            DestinationPath = destinationPath,
            BackupPath = backupPath,
            Phase = TransferJournalPhase.Prepared,
            UpdatedAt = DateTimeOffset.Now,
            Note = "已建立復原 journal，尚未變更目的地。"
        };

        try
        {
            return await Task.Run(
                () => _journalStore.Create(journal),
                cancellationToken);
        }
        catch (Exception ex)
        {
            _log.Error("建立傳送 journal", ex);
            throw new TransferJournalException(
                "無法建立傳送復原 journal；未變更目的地。",
                ex);
        }
    }

    private async Task<TransferJournal> UpdateJournalPhaseAsync(
        TransferJournal journal,
        TransferJournalPhase phase,
        string? note)
    {
        var updated = journal with
        {
            Phase = phase,
            UpdatedAt = DateTimeOffset.Now,
            Note = note
        };
        var error = await TryUpdateJournalAsync(updated);
        if (error is not null)
        {
            _log.Error("更新傳送 journal", new IOException(error));
        }

        return updated;
    }

    private async Task<string?> TryUpdateJournalAsync(TransferJournal journal)
    {
        try
        {
            await Task.Run(() => _journalStore.Update(journal));
            return null;
        }
        catch (Exception ex)
        {
            _log.Error("寫入傳送 journal", ex);
            return GetFriendlyError(ex);
        }
    }

    private async Task<string?> TryDeleteJournalAsync(Guid journalId)
    {
        try
        {
            await Task.Run(() => _journalStore.Delete(journalId));
            return null;
        }
        catch (Exception ex)
        {
            _log.Error("刪除傳送 journal", ex);
            return GetFriendlyError(ex);
        }
    }

    private static Task<bool> PathExistsAsync(string path)
    {
        return Task.Run(() => TransferFileSystem.PathExists(path));
    }

    private static string GetDisplayName(string fullPath)
    {
        var name = Path.GetFileName(Path.TrimEndingDirectorySeparator(fullPath));
        return string.IsNullOrWhiteSpace(name) ? fullPath : name;
    }

    private static bool IsUserCancellation(Exception exception)
    {
        return exception is OperationCanceledException ||
               exception.HResult == ErrorCancelledHResult ||
               (exception is COMException comException &&
                comException.HResult == ErrorCancelledHResult);
    }

    private static string GetFriendlyError(Exception exception)
    {
        if (exception is TransferJournalException journalException)
        {
            return journalException.Message;
        }

        if (IsUserCancellation(exception))
        {
            return "操作已取消。";
        }

        return exception.HResult switch
        {
            unchecked((int)0x80070005) => "存取遭拒。請檢查資料夾權限。",
            unchecked((int)0x80070020) => "檔案正被其他程式使用。",
            unchecked((int)0x80070021) => "檔案正被其他程式使用。",
            unchecked((int)0x80070070) => "磁碟空間不足。",
            unchecked((int)0x800700CE) => "檔案名稱太長或格式無效。",
            unchecked((int)0x80070003) => "找不到來源或目的地路徑。",
            _ when exception is UnauthorizedAccessException => "存取遭拒。請檢查資料夾權限。",
            _ when exception is PathTooLongException => "檔案名稱或路徑太長。",
            _ when exception is DirectoryNotFoundException => "找不到目的地資料夾。",
            _ when exception is FileNotFoundException => "找不到來源檔案。",
            _ when exception is IOException => "檔案作業失敗，請檢查磁碟、網路與檔案狀態。",
            _ => "Shell 檔案作業失敗，請檢查來源與目的地狀態。"
        };
    }

    private sealed record BackupRestoreOutcome(
        bool Success,
        string? FailedOutputPath,
        string? Error);

    private sealed class TransferJournalException : Exception
    {
        public TransferJournalException(string message, Exception innerException)
            : base(message, innerException)
        {
        }
    }

    private sealed class NullTransferJournalStore : ITransferJournalStore
    {
        public static NullTransferJournalStore Instance { get; } = new();

        public TransferJournal Create(TransferJournal journal) => journal;

        public void Update(TransferJournal journal)
        {
        }

        public void Delete(Guid id)
        {
        }

        public IReadOnlyList<TransferJournal> LoadPending() => [];
    }
}
