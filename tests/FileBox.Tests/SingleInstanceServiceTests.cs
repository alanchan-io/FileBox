using FileBox.Services;
using FileBox.Models;

namespace FileBox.Tests;

public sealed class SingleInstanceServiceTests
{
    [Fact]
    public async Task SecondInstance_NotifiesPrimaryThroughNamedPipe()
    {
        var suffix = Guid.NewGuid().ToString("N");
        var mutexName = $@"Local\FileBox.Tests.{suffix}";
        var pipeName = $"FileBox.Tests.{suffix}";
        using var primary = new SingleInstanceService(mutexName, pipeName);
        Assert.True(primary.IsPrimaryInstance);
        var activated = new TaskCompletionSource(
            TaskCreationOptions.RunContinuationsAsynchronously);
        primary.ActivationRequested += (_, _) => activated.TrySetResult();
        primary.StartListening();

        using var secondary = new SingleInstanceService(mutexName, pipeName);
        Assert.False(secondary.IsPrimaryInstance);

        var notified = await secondary.NotifyPrimaryAsync(
            TimeSpan.FromSeconds(3));

        Assert.True(notified);
        await activated.Task.WaitAsync(TimeSpan.FromSeconds(3));
    }

    [Fact]
    public async Task AddMessage_ForwardsUnicodePathsToPrimary()
    {
        var suffix = Guid.NewGuid().ToString("N");
        var mutexName = $@"Local\FileBox.Tests.{suffix}";
        var pipeName = $"FileBox.Tests.{suffix}";
        using var primary = new SingleInstanceService(mutexName, pipeName);
        var received = new TaskCompletionSource<Models.SingleInstanceAddRequest>(
            TaskCreationOptions.RunContinuationsAsynchronously);
        primary.AddRequested += (_, request) => received.TrySetResult(request);
        primary.StartListening();
        using var secondary = new SingleInstanceService(mutexName, pipeName);
        string[] paths =
        [
            @"C:\報告 檔案.txt",
            @"C:\相片 😀\資料夾"
        ];

        var notified = await secondary.NotifyPrimaryAddAsync(
            paths,
            TimeSpan.FromSeconds(3));
        var request = await received.Task.WaitAsync(TimeSpan.FromSeconds(3));

        Assert.True(notified);
        Assert.Equal(paths, request.Paths);
    }
}
