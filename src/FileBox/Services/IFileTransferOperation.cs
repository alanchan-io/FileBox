using FileBox.Models;

namespace FileBox.Services;

public interface IFileTransferOperation
{
    Task ExecuteAsync(
        string sourcePath,
        string destinationFolder,
        TransferMode mode,
        CancellationToken cancellationToken);
}
