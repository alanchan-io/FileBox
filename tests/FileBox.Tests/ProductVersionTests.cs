using System.Diagnostics;

namespace FileBox.Tests;

public sealed class ProductVersionTests
{
    [Fact]
    public void FileBoxAssemblyAndFileMetadata_AreVersion020()
    {
        var assembly = typeof(FileBox.App).Assembly;
        Assert.Equal(new Version(0, 2, 0, 0), assembly.GetName().Version);

        var location = assembly.Location;
        Assert.False(string.IsNullOrWhiteSpace(location));
        var versionInfo = FileVersionInfo.GetVersionInfo(location);
        Assert.StartsWith("0.2.0", versionInfo.FileVersion);
        Assert.StartsWith("0.2.0", versionInfo.ProductVersion);
    }
}
