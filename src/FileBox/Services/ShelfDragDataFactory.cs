using System.Windows;
using FileBox.Models;

namespace FileBox.Services;

public static class ShelfDragDataFactory
{
    public const string PreferredDropEffectFormat = "Preferred DropEffect";

    public static DataObject Create(
        IReadOnlyList<string> paths,
        TransferMode mode)
    {
        ArgumentNullException.ThrowIfNull(paths);
        if (paths.Count == 0)
        {
            throw new ArgumentException("拖出路徑不可為空。", nameof(paths));
        }

        var data = new DataObject();
        data.SetData(DataFormats.FileDrop, paths.ToArray());

        var effect = mode == TransferMode.Copy
            ? DragDropEffects.Copy
            : DragDropEffects.Move;
        var effectsBytes = BitConverter.GetBytes((int)effect);
        data.SetData(
            PreferredDropEffectFormat,
            new MemoryStream(effectsBytes, writable: false));
        return data;
    }
}
