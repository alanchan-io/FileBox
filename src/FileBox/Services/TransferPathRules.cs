namespace FileBox.Services;

public enum TransferPathState
{
    Ready,
    SamePath,
    SourceMissing,
    DestinationMissing,
    InvalidPath,
    DirectoryIntoItself,
    DestinationExists
}

public sealed record TransferPathDecision(
    TransferPathState State,
    string? SourcePath,
    string? DestinationPath,
    string? Message = null)
{
    public bool IsReady => State is TransferPathState.Ready or TransferPathState.DestinationExists;
}

public static class TransferPathRules
{
    public static TransferPathDecision Evaluate(string sourcePath, string destinationFolder)
    {
        try
        {
            if (string.IsNullOrWhiteSpace(sourcePath) ||
                string.IsNullOrWhiteSpace(destinationFolder))
            {
                return new TransferPathDecision(
                    TransferPathState.InvalidPath,
                    sourcePath,
                    null,
                    "路徑無效。");
            }

            var normalizedSource = StagingStore.NormalizePath(sourcePath);
            var normalizedDestinationFolder = StagingStore.NormalizePath(destinationFolder);
            var isDirectory = Directory.Exists(normalizedSource);

            if (!isDirectory && !File.Exists(normalizedSource))
            {
                return new TransferPathDecision(
                    TransferPathState.SourceMissing,
                    normalizedSource,
                    null,
                    "找不到來源。");
            }

            if (!Directory.Exists(normalizedDestinationFolder))
            {
                return new TransferPathDecision(
                    TransferPathState.DestinationMissing,
                    normalizedSource,
                    normalizedDestinationFolder,
                    "找不到目的地資料夾。");
            }

            var name = Path.GetFileName(normalizedSource);
            if (string.IsNullOrWhiteSpace(name))
            {
                return new TransferPathDecision(
                    TransferPathState.InvalidPath,
                    normalizedSource,
                    null,
                    "無法判斷項目名稱。");
            }

            var destinationPath = StagingStore.NormalizePath(
                Path.Combine(normalizedDestinationFolder, name));

            if (string.Equals(normalizedSource, destinationPath, StringComparison.OrdinalIgnoreCase))
            {
                return new TransferPathDecision(
                    TransferPathState.SamePath,
                    normalizedSource,
                    destinationPath,
                    "來源與目的地相同，已略過。");
            }

            if (isDirectory && IsSameOrChild(normalizedDestinationFolder, normalizedSource))
            {
                return new TransferPathDecision(
                    TransferPathState.DirectoryIntoItself,
                    normalizedSource,
                    destinationPath,
                    "不能把資料夾移動到它自己的子資料夾。");
            }

            if (File.Exists(destinationPath) || Directory.Exists(destinationPath))
            {
                return new TransferPathDecision(
                    TransferPathState.DestinationExists,
                    normalizedSource,
                    destinationPath,
                    "目的地已有同名項目。");
            }

            return new TransferPathDecision(
                TransferPathState.Ready,
                normalizedSource,
                destinationPath);
        }
        catch (Exception ex) when (
            ex is ArgumentException or NotSupportedException or PathTooLongException or
            UnauthorizedAccessException or IOException or System.Security.SecurityException)
        {
            return new TransferPathDecision(
                TransferPathState.InvalidPath,
                sourcePath,
                null,
                "路徑無效或無法存取。");
        }
    }

    public static bool IsSameOrChild(string candidatePath, string parentPath)
    {
        try
        {
            var candidate = StagingStore.NormalizePath(candidatePath);
            var parent = StagingStore.NormalizePath(parentPath);
            var parentWithSeparator = parent.EndsWith(Path.DirectorySeparatorChar)
                ? parent
                : parent + Path.DirectorySeparatorChar;

            return string.Equals(candidate, parent, StringComparison.OrdinalIgnoreCase) ||
                   candidate.StartsWith(parentWithSeparator, StringComparison.OrdinalIgnoreCase);
        }
        catch (Exception ex) when (
            ex is ArgumentException or NotSupportedException or PathTooLongException)
        {
            return true;
        }
    }
}
