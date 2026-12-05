using FileBox.Services;

namespace FileBox.Tests;

public sealed class FileLogServiceTests
{
    [Fact]
    public void Error_LogsMethodNamesWithoutSourcePaths()
    {
        using var directory = new TestDirectory();
        var path = Path.Combine(directory.Path, "filebox.log");
        var service = new FileLogService(path);
        Exception captured;
        try
        {
            ThrowFromTestMethod();
            throw new InvalidOperationException("unreachable");
        }
        catch (Exception ex)
        {
            captured = ex;
        }

        service.Error("測試例外", captured);
        var log = File.ReadAllText(path);

        Assert.Contains(nameof(ThrowFromTestMethod), log);
        Assert.DoesNotContain(@"C:\", log);
        Assert.DoesNotContain("unreachable", log);
    }

    private static void ThrowFromTestMethod()
    {
        throw new IOException("secret path-like message");
    }
}
