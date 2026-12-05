using FileBox.Models;

namespace FileBox.Services;

public interface IExplorerSelectionService
{
    ExplorerContext? LastExplorerContext { get; }

    ExplorerContext? ReadForegroundSelection();
}
