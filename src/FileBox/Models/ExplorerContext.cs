namespace FileBox.Models;

public sealed record ExplorerContext(
    nint WindowHandle,
    string? CurrentFolder,
    IReadOnlyList<string> SelectedPaths)
{
    public bool IsExplorer => WindowHandle != nint.Zero;
}
