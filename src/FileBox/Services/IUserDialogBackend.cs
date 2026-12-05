using System.Windows;

namespace FileBox.Services;

public interface IUserDialogBackend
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
