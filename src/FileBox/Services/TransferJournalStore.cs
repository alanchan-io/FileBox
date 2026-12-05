using System.Text.Json;
using System.Text.Json.Serialization;
using FileBox.Models;

namespace FileBox.Services;

public sealed class TransferJournalStore : ITransferJournalStore
{
    private static readonly JsonSerializerOptions JsonOptions = new()
    {
        WriteIndented = true,
        PropertyNamingPolicy = JsonNamingPolicy.CamelCase,
        Converters = { new JsonStringEnumConverter() }
    };

    private readonly object _sync = new();

    public TransferJournalStore(string? journalDirectory = null)
    {
        JournalDirectory = journalDirectory ?? Path.Combine(
            Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData),
            "FileBox",
            "transfers");
    }

    public string JournalDirectory { get; }

    public TransferJournal Create(TransferJournal journal)
    {
        lock (_sync)
        {
            Directory.CreateDirectory(JournalDirectory);
            WriteAtomic(journal);
            return journal;
        }
    }

    public void Update(TransferJournal journal)
    {
        lock (_sync)
        {
            Directory.CreateDirectory(JournalDirectory);
            WriteAtomic(journal with
            {
                UpdatedAt = DateTimeOffset.Now
            });
        }
    }

    public void Delete(Guid id)
    {
        lock (_sync)
        {
            var path = GetJournalPath(id);
            if (File.Exists(path))
            {
                File.Delete(path);
            }
        }
    }

    public IReadOnlyList<TransferJournal> LoadPending()
    {
        lock (_sync)
        {
            if (!Directory.Exists(JournalDirectory))
            {
                return [];
            }

            var journals = new List<TransferJournal>();
            foreach (var path in Directory.EnumerateFiles(
                         JournalDirectory,
                         "transfer-*.json",
                         SearchOption.TopDirectoryOnly))
            {
                try
                {
                    var json = File.ReadAllText(path);
                    var journal = JsonSerializer.Deserialize<TransferJournal>(
                        json,
                        JsonOptions);
                    if (journal is not null &&
                        journal.Id != Guid.Empty &&
                        !string.IsNullOrWhiteSpace(journal.DestinationPath))
                    {
                        journals.Add(journal);
                    }
                }
                catch (Exception ex) when (
                    ex is IOException or UnauthorizedAccessException or
                    JsonException or NotSupportedException)
                {
                    // Keep malformed journals on disk for manual inspection.
                }
            }

            return journals
                .OrderBy(journal => journal.UpdatedAt)
                .ToArray();
        }
    }

    internal string GetJournalPath(Guid id)
    {
        return Path.Combine(JournalDirectory, $"transfer-{id:N}.json");
    }

    private void WriteAtomic(TransferJournal journal)
    {
        var path = GetJournalPath(journal.Id);
        var tempPath = path + ".tmp";
        var json = JsonSerializer.Serialize(journal, JsonOptions);
        File.WriteAllText(tempPath, json);
        File.Move(tempPath, path, overwrite: true);
    }
}
