using FileBox.Models;

namespace FileBox.Services;

public interface ITransferService
{
    Task<TransferBatchResult> TransferAsync(
        IReadOnlyList<ShelfItem> items,
        string destinationFolder,
        TransferMode mode,
        Func<TransferConflict, Task<TransferConflictDecision>>? resolveConflict,
        IProgress<TransferProgress>? progress,
        CancellationToken cancellationToken);
}
