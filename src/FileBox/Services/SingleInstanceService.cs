using System.IO.Pipes;
using System.Text;
using System.Text.Json;
using FileBox.Models;

namespace FileBox.Services;

public sealed class SingleInstanceService : ISingleInstanceService
{
    private const string DefaultMutexName = @"Local\FileBox.SingleInstance";
    private const string DefaultPipeName = "FileBox.SingleInstance.Show";
    private readonly Mutex _mutex;
    private readonly bool _ownsMutex;
    private readonly string _pipeName;
    private readonly CancellationTokenSource _shutdown = new();
    private Task? _listenTask;
    private bool _disposed;

    public SingleInstanceService(
        string mutexName = DefaultMutexName,
        string pipeName = DefaultPipeName)
    {
        _mutex = new Mutex(initiallyOwned: true, mutexName, out var createdNew);
        _pipeName = pipeName;
        IsPrimaryInstance = createdNew;
        _ownsMutex = createdNew;
    }

    public bool IsPrimaryInstance { get; }

    public event EventHandler? ActivationRequested;

    public event EventHandler<SingleInstanceAddRequest>? AddRequested;

    public void StartListening()
    {
        if (!IsPrimaryInstance || _listenTask is not null)
        {
            return;
        }

        _listenTask = ListenLoopAsync(_shutdown.Token);
    }

    public Task<bool> NotifyPrimaryAsync(TimeSpan timeout)
    {
        return NotifyPrimaryMessageAsync("show", timeout);
    }

    public Task<bool> NotifyPrimaryAddAsync(
        IReadOnlyList<string> paths,
        TimeSpan timeout)
    {
        ArgumentNullException.ThrowIfNull(paths);
        if (paths.Count == 0)
        {
            return Task.FromResult(false);
        }

        var message = JsonSerializer.Serialize(new
        {
            type = "add",
            paths
        });
        return NotifyPrimaryMessageAsync(message, timeout);
    }

    private async Task<bool> NotifyPrimaryMessageAsync(
        string message,
        TimeSpan timeout)
    {
        if (IsPrimaryInstance)
        {
            return true;
        }

        var deadline = DateTimeOffset.UtcNow + timeout;
        while (DateTimeOffset.UtcNow < deadline)
        {
            try
            {
                await using var client = new NamedPipeClientStream(
                    ".",
                    _pipeName,
                    PipeDirection.Out,
                    PipeOptions.Asynchronous);
                await client.ConnectAsync(300);

                await using var writer = new StreamWriter(
                    client,
                    new UTF8Encoding(false),
                    leaveOpen: false);
                await writer.WriteLineAsync(message);
                await writer.FlushAsync();
                return true;
            }
            catch (Exception ex) when (
                ex is IOException or TimeoutException or UnauthorizedAccessException)
            {
                await Task.Delay(75);
            }
        }

        return false;
    }

    public void Dispose()
    {
        if (_disposed)
        {
            return;
        }

        _disposed = true;
        _shutdown.Cancel();
        _shutdown.Dispose();

        if (_ownsMutex)
        {
            try
            {
                _mutex.ReleaseMutex();
            }
            catch (ApplicationException)
            {
                // The ownership may already have been lost during abnormal shutdown.
            }
        }

        _mutex.Dispose();
    }

    private async Task ListenLoopAsync(CancellationToken cancellationToken)
    {
        while (!cancellationToken.IsCancellationRequested)
        {
            try
            {
                await using var server = new NamedPipeServerStream(
                    _pipeName,
                    PipeDirection.In,
                    1,
                    PipeTransmissionMode.Byte,
                    PipeOptions.Asynchronous);

                await server.WaitForConnectionAsync(cancellationToken);
                using var reader = new StreamReader(server, Encoding.UTF8, leaveOpen: true);
                var message = await reader.ReadLineAsync(cancellationToken);
                if (string.Equals(message, "show", StringComparison.OrdinalIgnoreCase))
                {
                    ActivationRequested?.Invoke(this, EventArgs.Empty);
                    continue;
                }

                if (TryReadAddMessage(message, out var paths))
                {
                    AddRequested?.Invoke(
                        this,
                        new SingleInstanceAddRequest(paths));
                }
            }
            catch (OperationCanceledException) when (cancellationToken.IsCancellationRequested)
            {
                return;
            }
            catch (Exception)
            {
                if (!cancellationToken.IsCancellationRequested)
                {
                    await Task.Delay(100, cancellationToken);
                }
            }
        }
    }

    private static bool TryReadAddMessage(
        string? message,
        out IReadOnlyList<string> paths)
    {
        paths = [];
        if (string.IsNullOrWhiteSpace(message) ||
            !message.TrimStart().StartsWith('{'))
        {
            return false;
        }

        try
        {
            using var document = JsonDocument.Parse(message);
            var root = document.RootElement;
            if (!root.TryGetProperty("type", out var type) ||
                !string.Equals(
                    type.GetString(),
                    "add",
                    StringComparison.OrdinalIgnoreCase) ||
                !root.TryGetProperty("paths", out var pathsElement) ||
                pathsElement.ValueKind != JsonValueKind.Array)
            {
                return false;
            }

            var parsedPaths = new List<string>();
            foreach (var pathElement in pathsElement.EnumerateArray())
            {
                if (pathElement.ValueKind != JsonValueKind.String)
                {
                    return false;
                }

                parsedPaths.Add(pathElement.GetString() ?? string.Empty);
            }

            if (parsedPaths.Count == 0)
            {
                return false;
            }

            paths = parsedPaths;
            return true;
        }
        catch (Exception ex) when (
            ex is JsonException or InvalidOperationException)
        {
            return false;
        }
    }
}
