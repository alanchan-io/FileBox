using System.Windows;

namespace FileBox.Services;

public interface IUserDialogService
{
    MessageBoxResult Show(
        Window? owner,
        string message,
        string caption,
        MessageBoxButton button,
        MessageBoxImage image,
        MessageBoxResult defaultResult);
}
