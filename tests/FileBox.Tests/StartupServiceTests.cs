using FileBox.Services;

namespace FileBox.Tests;

public sealed class StartupServiceTests
{
    [Theory]
    [InlineData("\"C:\\Apps\\FileBox.exe\"", "C:\\Apps\\FileBox.exe", true)]
    [InlineData("C:\\Apps\\FileBox.exe", "c:\\apps\\filebox.exe", true)]
    [InlineData("\"C:\\Old\\FileBox.exe\"", "C:\\Apps\\FileBox.exe", false)]
    public void IsCurrentExecutable_ComparesFullPath(
        string registered,
        string current,
        bool expected)
    {
        Assert.Equal(
            expected,
            StartupService.IsCurrentExecutable(registered, current));
    }
}
