using System.Windows;

namespace FileBox.Services;

public sealed class UserDialogService(
    IUserDialogBackend? backend = null) : IUserDialogService
{
    private readonly IUserDialogBackend _backend =
        backend ?? new WpfUserDialogBackend();

    public MessageBoxResult Show(
        Window? owner,
        string message,
        string caption,
        MessageBoxButton button,
        MessageBoxImage image,
        MessageBoxResult defaultResult)
    {
        return owner is null
            ? _backend.Show(
                message,
                caption,
                button,
                image,
                defaultResult)
            : _backend.Show(
                owner,
                message,
                caption,
                button,
                image,
                defaultResult);
    }
}
