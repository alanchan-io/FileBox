using System.Runtime.InteropServices;
using FileBox.Services;

namespace FileBox.Tests;

public sealed class CommandLineParserTests
{
    [Fact]
    public void Parse_NoArguments_StaysIdle()
    {
        var result = CommandLineParser.Parse([]);

        Assert.True(result.Success);
        Assert.False(result.Request.HasPaths);
    }

    [Fact]
    public void Parse_SingleAndMultipleAddPaths()
    {
        var single = CommandLineParser.Parse(
            [@"--add", @"C:\檔案.txt"]);
        var multiple = CommandLineParser.Parse(
            [
                "--add",
                @"C:\One\檔案.txt",
                @"C:\Two\資料夾",
                @"C:\Three\emoji 😀.txt"
            ]);

        Assert.True(single.Success);
        Assert.Equal([@"C:\檔案.txt"], single.Request.Paths);
        Assert.True(multiple.Success);
        Assert.Equal(3, multiple.Request.Paths.Count);
    }

    [Fact]
    public void Parse_AddAllowsRelativePathBeginningWithDoubleDash()
    {
        var result = CommandLineParser.Parse(
            ["--add", "--weird.txt", "--another-folder"],
            pathExists: path => path is "--weird.txt" or "--another-folder");

        Assert.True(result.Success);
        Assert.Equal(
            ["--weird.txt", "--another-folder"],
            result.Request.Paths);
    }

    [Fact]
    public void Parse_AddRejectsUnknownOptionThatIsNotAPath()
    {
        var result = CommandLineParser.Parse(
            ["--add", "--unknown"],
            pathExists: _ => false);

        Assert.False(result.Success);
        Assert.Contains("未知參數或無效路徑", result.Error);
    }

    [Fact]
    public void Parse_DoubleDashTerminatesAddAndPreservesKnownOptionNames()
    {
        var result = CommandLineParser.Parse(
            ["--add", "--", "--manifest", "--weird.txt"],
            pathExists: _ => false);

        Assert.True(result.Success);
        Assert.Equal(
            ["--manifest", "--weird.txt"],
            result.Request.Paths);
    }

    [Fact]
    public void Parse_UsesWindowsQuotingRulesForSpacesUnicodeAndEmoji()
    {
        var raw =
            "\"FileBox.exe\" --add " +
            "\"C:\\資料 夾\\報告 檔.txt\" " +
            "\"C:\\相片 😀\\第二 個.png\"";
        var args = SplitWithWindowsRules(raw).Skip(1).ToArray();

        var result = CommandLineParser.Parse(args);

        Assert.True(result.Success);
        Assert.Equal(
            [
                @"C:\資料 夾\報告 檔.txt",
                @"C:\相片 😀\第二 個.png"
            ],
            result.Request.Paths);
    }

    [Fact]
    public void Parse_ManifestAndAddAreCombined()
    {
        var readerCalls = 0;
        var result = CommandLineParser.Parse(
            [
                "--add",
                @"C:\直接.txt",
                "--manifest",
                @"C:\清單.json"
            ],
            _ =>
            {
                readerCalls++;
                return """["C:\\清單\\中文.txt","C:\\清單\\emoji 😀.txt"]""";
            });

        Assert.True(result.Success);
        Assert.Equal(1, readerCalls);
        Assert.Equal(
            [
                @"C:\直接.txt",
                @"C:\清單\中文.txt",
                @"C:\清單\emoji 😀.txt"
            ],
            result.Request.Paths);
    }

    [Theory]
    [InlineData("--add")]
    [InlineData("--manifest")]
    [InlineData("--unknown")]
    [InlineData("build")]
    public void Parse_RejectsInvalidArguments(string argument)
    {
        var result = CommandLineParser.Parse([argument]);

        Assert.False(result.Success);
        Assert.False(string.IsNullOrWhiteSpace(result.Error));
    }

    [Theory]
    [InlineData("not-json")]
    [InlineData("{\"path\":\"x\"}")]
    [InlineData("[\"ok\",42]")]
    [InlineData("[]")]
    public void Parse_RejectsInvalidManifest(string json)
    {
        var result = CommandLineParser.Parse(
            ["--manifest", @"C:\manifest.json"],
            _ => json);

        Assert.False(result.Success);
        Assert.Contains("manifest", result.Error, StringComparison.OrdinalIgnoreCase);
    }

    [Fact]
    public async Task InvalidFilesystemPath_IsReportedByStagingStore()
    {
        var parsed = CommandLineParser.Parse(
            ["--add", @"C:\不存在\檔案.txt"]);
        var store = new StagingStore();

        var added = await store.AddPathsAsync(parsed.Request.Paths);

        Assert.True(parsed.Success);
        Assert.Equal(1, added.InvalidCount);
        Assert.Empty(store.Items);
    }

    private static string[] SplitWithWindowsRules(string commandLine)
    {
        var argv = CommandLineToArgvW(commandLine, out var count);
        if (argv == nint.Zero)
        {
            throw new InvalidOperationException("CommandLineToArgvW failed.");
        }

        try
        {
            var result = new string[count];
            for (var index = 0; index < count; index++)
            {
                var value = Marshal.ReadIntPtr(argv, index * IntPtr.Size);
                result[index] = Marshal.PtrToStringUni(value) ??
                                string.Empty;
            }

            return result;
        }
        finally
        {
            _ = LocalFree(argv);
        }
    }

    [DllImport("shell32.dll", CharSet = CharSet.Unicode, SetLastError = true)]
    private static extern nint CommandLineToArgvW(
        string commandLine,
        out int argumentCount);

    [DllImport("kernel32.dll")]
    private static extern nint LocalFree(nint memory);
}
