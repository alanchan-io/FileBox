using System.Runtime.ExceptionServices;
using System.Windows;
using System.Windows.Threading;

namespace FileBox.Tests;

public sealed class WpfUiTestHost : IDisposable
{
    private readonly ManualResetEventSlim _ready = new(false);
    private readonly Thread _thread;
    private Dispatcher? _dispatcher;
    private System.Windows.Application? _application;
    private Exception? _startupFailure;
    private bool _disposed;

    public WpfUiTestHost()
    {
        _thread = new Thread(RunDispatcher)
        {
            IsBackground = true,
            Name = "FileBox WPF test host"
        };
        _thread.SetApartmentState(ApartmentState.STA);
        _thread.Start();

        if (!_ready.Wait(TimeSpan.FromSeconds(10)))
        {
            throw new TimeoutException("WPF 測試執行緒未在時限內啟動。");
        }

        if (_startupFailure is not null)
        {
            ExceptionDispatchInfo.Capture(_startupFailure).Throw();
        }
    }

    public System.Windows.Application Application =>
        _application ??
        throw new InvalidOperationException("WPF 測試應用程式尚未啟動。");

    public void Invoke(Action action)
    {
        _ = Invoke(
            () =>
            {
                action();
                return true;
            });
    }

    public T Invoke<T>(Func<T> action)
    {
        ObjectDisposedException.ThrowIf(_disposed, this);
        var dispatcher = _dispatcher ??
                         throw new InvalidOperationException(
                             "WPF 測試 Dispatcher 尚未啟動。");
        var completed = new ManualResetEventSlim(false);
        Exception? failure = null;
        T result = default!;

        dispatcher.BeginInvoke(
            DispatcherPriority.Normal,
            new Action(() =>
            {
                try
                {
                    result = action();
                }
                catch (Exception ex)
                {
                    failure = ex;
                }
                finally
                {
                    completed.Set();
                }
            }));

        if (!completed.Wait(TimeSpan.FromSeconds(15)))
        {
            throw new TimeoutException("WPF 測試動作未在時限內完成。");
        }

        if (failure is not null)
        {
            ExceptionDispatchInfo.Capture(failure).Throw();
        }

        return result;
    }

    public void Dispose()
    {
        if (_disposed)
        {
            return;
        }

        _disposed = true;
        try
        {
            if (_dispatcher is not null &&
                !_dispatcher.HasShutdownStarted &&
                !_dispatcher.HasShutdownFinished)
            {
                _dispatcher.Invoke(
                    DispatcherPriority.Send,
                    new Action(() => _application?.Shutdown()));
            }
        }
        catch (InvalidOperationException)
        {
        }
        catch (TaskCanceledException)
        {
        }
        finally
        {
            _thread.Join(TimeSpan.FromSeconds(5));
            _ready.Dispose();
        }
    }

    private void RunDispatcher()
    {
        try
        {
            _dispatcher = Dispatcher.CurrentDispatcher;
            _application = new System.Windows.Application
            {
                ShutdownMode = ShutdownMode.OnExplicitShutdown
            };
            _application.Resources.MergedDictionaries.Add(
                new ResourceDictionary
                {
                    Source = new Uri(
                        "pack://application:,,,/FileBox;component/Resources/Theme.xaml",
                        UriKind.Absolute)
                });
            _ready.Set();
            Dispatcher.Run();
        }
        catch (Exception ex)
        {
            _startupFailure = ex;
            _ready.Set();
        }
    }
}
