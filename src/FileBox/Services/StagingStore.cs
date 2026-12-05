using System.Collections.ObjectModel;
using FileBox.Models;

namespace FileBox.Services;

public sealed class StagingStore : IStagingStore
{
    public const int MaximumItems = 50;

    private readonly object _sync = new();
    private readonly List<ShelfItem> _items = [];

    public int Count
    {
        get
        {
            lock (_sync)
            {
                return _items.Count;
            }
        }
    }

    public IReadOnlyList<ShelfItem> Items
    {
        get
        {
            lock (_sync)
            {
                return new ReadOnlyCollection<ShelfItem>(_items.ToArray());
            }
        }
    }

    public event EventHandler? Changed;

    public StagingAddResult AddPaths(IEnumerable<string> paths)
    {
        ArgumentNullException.ThrowIfNull(paths);
        return AddPathsCore(paths, CancellationToken.None);
    }

    public Task<StagingAddResult> AddPathsAsync(
        IEnumerable<string> paths,
        CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(paths);
        var materialized = paths.ToArray();
        return Task.Run(
            () => AddPathsCore(materialized, cancellationToken),
            cancellationToken);
    }

    public Task UpdateMissingStatesAsync(
        CancellationToken cancellationToken = default)
    {
        ShelfItem[] snapshot;
        lock (_sync)
        {
            snapshot = _items.ToArray();
        }

        return Task.Run(
            () =>
            {
                var missingByPath = new Dictionary<string, bool>(
                    StringComparer.OrdinalIgnoreCase);
                foreach (var item in snapshot)
                {
                    cancellationToken.ThrowIfCancellationRequested();
                    missingByPath[item.FullPath] = !File.Exists(item.FullPath) &&
                                                    !Directory.Exists(item.FullPath);
                }

                var changed = false;
                lock (_sync)
                {
                    foreach (var item in _items)
                    {
                        if (missingByPath.TryGetValue(item.FullPath, out var missing) &&
                            item.IsMissing != missing)
                        {
                            item.IsMissing = missing;
                            changed = true;
                        }
                    }
                }

                if (changed)
                {
                    Changed?.Invoke(this, EventArgs.Empty);
                }
            },
            cancellationToken);
    }

    private StagingAddResult AddPathsCore(
        IEnumerable<string> paths,
        CancellationToken cancellationToken)
    {
        var invalidPaths = new List<string>();
        var added = 0;
        var duplicates = 0;
        var capacityRejected = 0;
        var changed = false;

        lock (_sync)
        {
            var existing = new HashSet<string>(
                _items.Select(item => item.FullPath),
                StringComparer.OrdinalIgnoreCase);

            foreach (var suppliedPath in paths)
            {
                cancellationToken.ThrowIfCancellationRequested();
                if (_items.Count >= MaximumItems)
                {
                    capacityRejected++;
                    continue;
                }

                if (string.IsNullOrWhiteSpace(suppliedPath))
                {
                    invalidPaths.Add(suppliedPath ?? string.Empty);
                    continue;
                }

                string? normalized = null;
                bool isDirectory;
                try
                {
                    normalized = NormalizePath(suppliedPath);
                    isDirectory = Directory.Exists(normalized);
                    if (!isDirectory && !File.Exists(normalized))
                    {
                        invalidPaths.Add(suppliedPath);
                        continue;
                    }
                }
                catch (Exception ex) when (
                    ex is ArgumentException or NotSupportedException or PathTooLongException or
                    UnauthorizedAccessException or IOException or System.Security.SecurityException)
                {
                    invalidPaths.Add(suppliedPath);
                    continue;
                }

                if (!existing.Add(normalized))
                {
                    duplicates++;
                    continue;
                }

                _items.Add(new ShelfItem
                {
                    FullPath = normalized,
                    IsDirectory = isDirectory,
                    AddedAt = DateTimeOffset.Now
                });
                added++;
                changed = true;
            }
        }

        if (changed)
        {
            Changed?.Invoke(this, EventArgs.Empty);
        }

        return new StagingAddResult(
            added,
            duplicates,
            invalidPaths.Count,
            capacityRejected,
            invalidPaths);
    }

    public bool Remove(string fullPath)
    {
        if (string.IsNullOrWhiteSpace(fullPath))
        {
            return false;
        }

        bool removed;
        lock (_sync)
        {
            removed = _items.RemoveAll(
                item => string.Equals(item.FullPath, fullPath, StringComparison.OrdinalIgnoreCase)) > 0;
        }

        if (removed)
        {
            Changed?.Invoke(this, EventArgs.Empty);
        }

        return removed;
    }

    public void Clear()
    {
        var changed = false;
        lock (_sync)
        {
            if (_items.Count > 0)
            {
                _items.Clear();
                changed = true;
            }
        }

        if (changed)
        {
            Changed?.Invoke(this, EventArgs.Empty);
        }
    }

    public void UpdateMissingStates()
    {
        var changed = false;
        lock (_sync)
        {
            foreach (var item in _items)
            {
                var missing = !File.Exists(item.FullPath) && !Directory.Exists(item.FullPath);
                if (item.IsMissing != missing)
                {
                    item.IsMissing = missing;
                    changed = true;
                }
            }
        }

        if (changed)
        {
            Changed?.Invoke(this, EventArgs.Empty);
        }
    }

    public bool Contains(string fullPath)
    {
        lock (_sync)
        {
            return _items.Any(
                item => string.Equals(item.FullPath, fullPath, StringComparison.OrdinalIgnoreCase));
        }
    }

    internal static string NormalizePath(string path)
    {
        var fullPath = Path.GetFullPath(path.Trim().Trim('"'));
        var root = Path.GetPathRoot(fullPath);
        return !string.IsNullOrEmpty(root) &&
               string.Equals(fullPath, root, StringComparison.OrdinalIgnoreCase)
            ? fullPath
            : Path.TrimEndingDirectorySeparator(fullPath);
    }
}
