using FileBox.Services;

namespace FileBox.Tests;

public sealed class TransferPathRulesTests
{
    [Fact]
    public void Evaluate_ReturnsReadyForDistinctDestination()
    {
        using var directory = new TestDirectory();
        var source = directory.CreateFile("來源.txt");
        var destination = directory.CreateDirectory("目的地");

        var result = TransferPathRules.Evaluate(source, destination);

        Assert.Equal(TransferPathState.Ready, result.State);
        Assert.Equal(
            Path.Combine(destination, "來源.txt"),
            result.DestinationPath);
    }

    [Fact]
    public void Evaluate_SkipsSamePathAndFlagsCollision()
    {
        using var directory = new TestDirectory();
        var source = directory.CreateFile("同名.txt");

        var same = TransferPathRules.Evaluate(source, directory.Path);

        var otherDestination = directory.CreateDirectory("另一個");
        File.WriteAllText(Path.Combine(otherDestination, "同名.txt"), "existing");
        var collision = TransferPathRules.Evaluate(source, otherDestination);

        Assert.Equal(TransferPathState.SamePath, same.State);
        Assert.Equal(TransferPathState.DestinationExists, collision.State);
    }

    [Fact]
    public void Evaluate_BlocksDirectoryInsideItsOwnChild()
    {
        using var directory = new TestDirectory();
        var parent = directory.CreateDirectory("父資料夾");
        var child = directory.CreateDirectory("父資料夾/子資料夾");

        var result = TransferPathRules.Evaluate(parent, child);

        Assert.Equal(TransferPathState.DirectoryIntoItself, result.State);
    }

    [Fact]
    public void IsSameOrChild_DoesNotConfuseSimilarPrefix()
    {
        using var directory = new TestDirectory();
        var parent = directory.CreateDirectory("Box");
        var sibling = directory.CreateDirectory("BoxOther");

        Assert.True(TransferPathRules.IsSameOrChild(
            Path.Combine(parent, "child"),
            parent));
        Assert.False(TransferPathRules.IsSameOrChild(sibling, parent));
    }

    [Fact]
    public void Evaluate_ReportsMissingSourceAndDestination()
    {
        using var directory = new TestDirectory();
        var source = directory.CreateFile("來源.txt");
        var missingDestination = Path.Combine(directory.Path, "不存在");

        var missingSourceResult = TransferPathRules.Evaluate(
            Path.Combine(directory.Path, "不存在.txt"),
            directory.Path);
        var missingDestinationResult = TransferPathRules.Evaluate(
            source,
            missingDestination);

        Assert.Equal(TransferPathState.SourceMissing, missingSourceResult.State);
        Assert.Equal(
            TransferPathState.DestinationMissing,
            missingDestinationResult.State);
    }
}
