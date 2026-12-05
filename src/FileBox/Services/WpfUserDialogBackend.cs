using System.Windows;

namespace FileBox.Services;

public sealed class WpfUserDialogBackend : IUserDialogBackend
{
    private readonly IMessageBoxApi _messageBoxApi;

    public WpfUserDialogBackend()
        : this(new WpfMessageBoxApi())
    {
    }

    internal WpfUserDialogBackend(IMessageBoxApi messageBoxApi)
    {
        _messageBoxApi = messageBoxApi;
    }

    public MessageBoxResult Show(
        string message,
        string caption,
        MessageBoxButton button,
        MessageBoxImage image,
        MessageBoxResult defaultResult)
    {
        return _messageBoxApi.Show(
            message,
            caption,
            button,
            image,
            defaultResult);
    }

    public MessageBoxResult Show(
        Window owner,
        string message,
        string caption,
        MessageBoxButton button,
        MessageBoxImage image,
        MessageBoxResult defaultResult)
    {
        return _messageBoxApi.Show(
            owner,
            message,
            caption,
            button,
            image,
            defaultResult);
    }
}

internal interface IMessageBoxApi
{
    MessageBoxResult Show(
        string message,
        string caption,
        MessageBoxButton button,
        MessageBoxImage image,
        MessageBoxResult defaultResult);

    MessageBoxResult Show(
        Window owner,
        string message,
        string caption,
        MessageBoxButton button,
        MessageBoxImage image,
        MessageBoxResult defaultResult);
}

internal sealed class WpfMessageBoxApi : IMessageBoxApi
{
    public MessageBoxResult Show(
        string message,
        string caption,
        MessageBoxButton button,
        MessageBoxImage image,
        MessageBoxResult defaultResult)
    {
        return MessageBox.Show(
            message,
            caption,
            button,
            image,
            defaultResult);
    }

    public MessageBoxResult Show(
        Window owner,
        string message,
        string caption,
        MessageBoxButton button,
        MessageBoxImage image,
        MessageBoxResult defaultResult)
    {
        return MessageBox.Show(
            owner,
            message,
            caption,
            button,
            image,
            defaultResult);
    }
}
