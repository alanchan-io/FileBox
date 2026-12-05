using System.Windows;
using System.Windows.Interop;
using System.Windows.Media.Imaging;
using FileBox.Interop;

namespace FileBox.Services;

public sealed class ShellItemIconService : IItemIconService
{
    public System.Windows.Media.ImageSource? LoadIcon(string fullPath, bool isDirectory)
    {
        var info = new NativeMethods.ShellFileInfo
        {
            DisplayName = string.Empty,
            TypeName = string.Empty
        };

        var result = NativeMethods.SHGetFileInfo(
            fullPath,
            isDirectory ? FileAttributes.Directory : FileAttributes.Normal,
            ref info,
            (uint)System.Runtime.InteropServices.Marshal.SizeOf<NativeMethods.ShellFileInfo>(),
            NativeMethods.ShgfiIcon | NativeMethods.ShgfiSmallIcon);

        if (result == nint.Zero || info.Icon == nint.Zero)
        {
            return null;
        }

        try
        {
            var image = Imaging.CreateBitmapSourceFromHIcon(
                info.Icon,
                Int32Rect.Empty,
                BitmapSizeOptions.FromEmptyOptions());
            image.Freeze();
            return image;
        }
        catch (Exception)
        {
            return null;
        }
        finally
        {
            _ = NativeMethods.DestroyIcon(info.Icon);
        }
    }
}
