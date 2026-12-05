using FileBox.ViewModels;

namespace FileBox.Tests;

public sealed class AsyncRelayCommandTests
{
    [Fact]
    public async Task Execute_ReportsExceptionLocallyInsteadOfEscapingAsyncVoid()
    {
        var observed = new TaskCompletionSource<Exception>(
            TaskCreationOptions.RunContinuationsAsynchronously);
        var expected = new InvalidOperationException("expected");
        var command = new AsyncRelayCommand(
            async () =>
            {
                await Task.Yield();
                throw expected;
            },
            operationName: "測試操作",
            handleException: exception => observed.TrySetResult(exception));

        command.Execute(null);

        var actual = await observed.Task.WaitAsync(TimeSpan.FromSeconds(3));
        Assert.Same(expected, actual);
    }
}
