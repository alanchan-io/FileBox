namespace FileBox.Services;

public interface ISingleInstanceService : IDisposable
{
    bool IsPrimaryInstance { get; }

    event EventHandler? ActivationRequested;

    event EventHandler<Models.SingleInstanceAddRequest>? AddRequested;

    void StartListening();

    Task<bool> NotifyPrimaryAsync(TimeSpan timeout);

    Task<bool> NotifyPrimaryAddAsync(
        IReadOnlyList<string> paths,
        TimeSpan timeout);
}
