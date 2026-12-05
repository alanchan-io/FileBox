namespace FileBox.Services;

internal static class TransferFileSystem
{
    internal const string BackupMarker = ".filebox-backup-";
    internal const string FailedMarker = ".filebox-failed-";
    internal const string PartialMarker = ".filebox-partial-";

    internal static bool PathExists(string path)
    {
        return File.Exists(path) || Directory.Exists(path);
    }

    internal static void MovePath(string source, string destination)
    {
        if (Directory.Exists(source) && !File.Exists(source))
        {
            Directory.Move(source, destination);
        }
        else
        {
            File.Move(source, destination);
        }
    }

    internal static void DeletePath(string path)
    {
        if (Directory.Exists(path) && !File.Exists(path))
        {
            Directory.Delete(path, recursive: true);
        }
        else
        {
            File.Delete(path);
        }
    }

    internal static string CreateBackupPath(string destinationPath)
    {
        return CreateArtifactPath(destinationPath, "backup");
    }

    internal static string CreateRecoveryPath(string destinationPath, string kind)
    {
        if (kind is not ("failed" or "partial"))
        {
            throw new ArgumentOutOfRangeException(nameof(kind));
        }

        return CreateArtifactPath(destinationPath, kind);
    }

    internal static bool IsArtifactPath(string path, string destinationPath)
    {
        try
        {
            var parent = Path.GetDirectoryName(Path.GetFullPath(destinationPath));
            var candidateParent = Path.GetDirectoryName(Path.GetFullPath(path));
            if (!string.Equals(parent, candidateParent, StringComparison.OrdinalIgnoreCase))
            {
                return false;
            }

            var name = Path.GetFileName(path);
            var destinationName = Path.GetFileName(destinationPath);
            var expectedPrefix = $".{destinationName}.filebox-";
            return name.StartsWith(
                       expectedPrefix,
                       StringComparison.OrdinalIgnoreCase) &&
                   (name.Contains(BackupMarker, StringComparison.OrdinalIgnoreCase) ||
                    name.Contains(FailedMarker, StringComparison.OrdinalIgnoreCase) ||
                    name.Contains(PartialMarker, StringComparison.OrdinalIgnoreCase));
        }
        catch (Exception ex) when (
            ex is ArgumentException or NotSupportedException or PathTooLongException)
        {
            return false;
        }
    }

    private static string CreateArtifactPath(string destinationPath, string kind)
    {
        var directory = Path.GetDirectoryName(destinationPath) ??
                        throw new IOException("目的地資料夾無效。");
        var name = Path.GetFileName(destinationPath);

        for (var attempt = 0; attempt < 100; attempt++)
        {
            var candidate = Path.Combine(
                directory,
                $".{name}.filebox-{kind}-{DateTime.Now:yyyyMMddHHmmss}-{Guid.NewGuid():N}");
            if (!PathExists(candidate))
            {
                return candidate;
            }
        }

        throw new IOException("無法建立可用的復原路徑。");
    }
}
