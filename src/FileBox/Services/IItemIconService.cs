using System.Windows.Media;

namespace FileBox.Services;

public interface IItemIconService
{
    ImageSource? LoadIcon(string fullPath, bool isDirectory);
}
