using FileBox.Models;
using Vanara.PInvoke;
using Vanara.Windows.Shell;

namespace FileBox.Services;

public sealed class ShellFileTransferOperation : IFileTransferOperation
{
    private const ShellFileOperations.OperationFlags OperationFlags =
        ShellFileOperations.OperationFlags.AllowUndo |
        ShellFileOperations.OperationFlags.NoConfirmMkDir |
        ShellFileOperations.OperationFlags.NoErrorUI |
        ShellFileOperations.OperationFlags.NoCopyHooks;

    public Task ExecuteAsync(
        string sourcePath,
        string destinationFolder,
        TransferMode mode,
        CancellationToken cancellationToken)
    {
        cancellationToken.ThrowIfCancellationRequested();

        var completion = new TaskCompletionSource(
            TaskCreationOptions.RunContinuationsAsynchronously);
        var thread = new Thread(() =>
        {
            try
            {
                cancellationToken.ThrowIfCancellationRequested();

                HRESULT operationResult = HRESULT.S_OK;
                var completionReported = false;
                using var operation = new ShellFileOperations
                {
                    Options = OperationFlags
                };
                using var source = new ShellItem(sourcePath);
                using var destination = new ShellFolder(destinationFolder);

                if (mode == TransferMode.Copy)
                {
                    operation.PostCopyItem += (_, args) =>
                    {
                        operationResult = args.Result;
                        completionReported = true;
                    };
                    operation.QueueCopyOperation(source, destination);
                }
                else
                {
                    operation.PostMoveItem += (_, args) =>
                    {
                        operationResult = args.Result;
                        completionReported = true;
                    };
                    operation.QueueMoveOperation(source, destination);
                }

                operation.PerformOperations();

                if (operation.AnyOperationsAborted)
                {
                    throw new OperationCanceledException("Shell 回報檔案作業已中止。");
                }

                if (!completionReported)
                {
                    throw new IOException("Shell 未回報檔案作業結果。");
                }

                operationResult.ThrowIfFailed();
                completion.TrySetResult();
            }
            catch (OperationCanceledException)
            {
                completion.TrySetCanceled(cancellationToken);
            }
            catch (Exception ex)
            {
                completion.TrySetException(ex);
            }
        })
        {
            IsBackground = true,
            Name = $"FileBox-ShellTransfer-{mode}"
        };

        thread.SetApartmentState(ApartmentState.STA);
        thread.Start();
        return completion.Task;
    }
}
