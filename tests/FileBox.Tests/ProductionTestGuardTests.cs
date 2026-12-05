namespace FileBox.Tests;

public sealed class ProductionTestGuardTests
{
    [Fact]
    public void ExistingFileBoxProcesses_ProduceClearPreconditionFailure()
    {
        var message = ProductionTestGuard.CreateExistingInstanceMessage(
            [2468, 1357, 2468]);

        Assert.Equal(
            "FileBox is already running (PID 1357, 2468); " +
            "close it before running production tests.",
            message);
    }

    [Fact]
    public void NoExistingFileBoxProcess_DoesNotReportFailure()
    {
        Assert.Null(
            ProductionTestGuard.CreateExistingInstanceMessage([]));
    }

    [Fact]
    public void RenamedReleaseExecutable_IsRecognizedAsFileBox()
    {
        Assert.True(
            ProductionTestGuard.IsFileBoxProcessName("FileBox"));
        Assert.True(
            ProductionTestGuard.IsFileBoxProcessName(
                "FileBox-v0.2.0-win-x64"));
        Assert.False(
            ProductionTestGuard.IsFileBoxProcessName("NotFileBox"));
    }
}
