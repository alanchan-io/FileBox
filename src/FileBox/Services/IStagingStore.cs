using FileBox.Models;

namespace FileBox.Services;

public interface IStagingStore
{
    int Count { get; }

    IReadOnlyList<ShelfItem> Items { get; }

    event EventHandler? Changed;

    StagingAddResult AddPaths(IEnumerable<string> paths);

    Task<StagingAddResult> AddPathsAsync(
        IEnumerable<string> paths,
        CancellationToken cancellationToken = default);

    bool Remove(string fullPath);

    void Clear();

    void UpdateMissingStates();

    Task UpdateMissingStatesAsync(
        CancellationToken cancellationToken = default);

    bool Contains(string fullPath);
}
