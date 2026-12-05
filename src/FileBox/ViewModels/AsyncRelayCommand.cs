using System.Windows.Input;
using System.Diagnostics;

namespace FileBox.ViewModels;

public sealed class AsyncRelayCommand : ICommand
{
    private readonly Func<Task> _execute;
    private readonly Func<bool>? _canExecute;
    private readonly Action<Exception> _handleException;
    private readonly string _operationName;
    private bool _isExecuting;

    public AsyncRelayCommand(
        Func<Task> execute,
        Func<bool>? canExecute = null,
        string operationName = "非同步操作",
        Action<Exception>? handleException = null)
    {
        _execute = execute;
        _canExecute = canExecute;
        _operationName = operationName;
        _handleException = handleException ??
            (exception => Trace.TraceError(
                $"{operationName}失敗：{exception.GetType().Name}"));
    }

    public event EventHandler? CanExecuteChanged;

    public bool CanExecute(object? parameter)
    {
        return !_isExecuting && (_canExecute?.Invoke() ?? true);
    }

    public async void Execute(object? parameter)
    {
        if (!CanExecute(parameter))
        {
            return;
        }

        _isExecuting = true;
        NotifyCanExecuteChanged();
        try
        {
            await _execute();
        }
        catch (Exception ex)
        {
            TryHandleException(ex);
        }
        finally
        {
            _isExecuting = false;
            NotifyCanExecuteChanged();
        }
    }

    public void NotifyCanExecuteChanged() => CanExecuteChanged?.Invoke(this, EventArgs.Empty);

    private void TryHandleException(Exception exception)
    {
        try
        {
            _handleException(exception);
        }
        catch (Exception handlerException)
        {
            Trace.TraceError(
                $"{_operationName}例外處理失敗：{handlerException.GetType().Name}");
        }
    }
}

public sealed class AsyncRelayCommand<T> : ICommand
{
    private readonly Func<T, Task> _execute;
    private readonly Predicate<T>? _canExecute;
    private readonly Action<Exception> _handleException;
    private readonly string _operationName;
    private bool _isExecuting;

    public AsyncRelayCommand(
        Func<T, Task> execute,
        Predicate<T>? canExecute = null,
        string operationName = "非同步操作",
        Action<Exception>? handleException = null)
    {
        _execute = execute;
        _canExecute = canExecute;
        _operationName = operationName;
        _handleException = handleException ??
            (exception => Trace.TraceError(
                $"{operationName}失敗：{exception.GetType().Name}"));
    }

    public event EventHandler? CanExecuteChanged;

    public bool CanExecute(object? parameter)
    {
        return !_isExecuting &&
               parameter is T value &&
               (_canExecute?.Invoke(value) ?? true);
    }

    public async void Execute(object? parameter)
    {
        if (!CanExecute(parameter) || parameter is not T value)
        {
            return;
        }

        _isExecuting = true;
        NotifyCanExecuteChanged();
        try
        {
            await _execute(value);
        }
        catch (Exception ex)
        {
            TryHandleException(ex);
        }
        finally
        {
            _isExecuting = false;
            NotifyCanExecuteChanged();
        }
    }

    public void NotifyCanExecuteChanged() => CanExecuteChanged?.Invoke(this, EventArgs.Empty);

    private void TryHandleException(Exception exception)
    {
        try
        {
            _handleException(exception);
        }
        catch (Exception handlerException)
        {
            Trace.TraceError(
                $"{_operationName}例外處理失敗：{handlerException.GetType().Name}");
        }
    }
}
