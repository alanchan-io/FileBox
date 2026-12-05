using System.Text.Json;
using System.Text.Json.Serialization;
using FileBox.Models;

namespace FileBox.Services;

public sealed class SettingsService : ISettingsService
{
    private static readonly JsonSerializerOptions JsonOptions = new()
    {
        WriteIndented = true,
        PropertyNamingPolicy = JsonNamingPolicy.CamelCase,
        ReadCommentHandling = JsonCommentHandling.Skip,
        AllowTrailingCommas = true,
        Converters = { new JsonStringEnumConverter(JsonNamingPolicy.CamelCase, false) }
    };

    private readonly object _sync = new();
    private AppSettings _current = new();

    public SettingsService(string? settingsPath = null)
    {
        SettingsPath = settingsPath ?? Path.Combine(
            Environment.GetFolderPath(Environment.SpecialFolder.ApplicationData),
            "FileBox",
            "settings.json");
    }

    public string SettingsPath { get; }

    public AppSettings Current
    {
        get
        {
            lock (_sync)
            {
                return _current.Clone();
            }
        }
    }

    public event EventHandler? Changed;

    public AppSettings Load()
    {
        lock (_sync)
        {
            if (!File.Exists(SettingsPath))
            {
                _current = new AppSettings();
                return _current.Clone();
            }

            try
            {
                var json = File.ReadAllText(SettingsPath);
                var loaded = JsonSerializer.Deserialize<AppSettings>(json, JsonOptions) ??
                             new AppSettings();
                Validate(loaded);
                _current = loaded;
            }
            catch (Exception ex) when (
                ex is JsonException or IOException or UnauthorizedAccessException or
                NotSupportedException or ArgumentException)
            {
                TryBackUpCorruptFile();
                _current = new AppSettings();
            }

            return _current.Clone();
        }
    }

    public void Save()
    {
        AppSettings snapshot;
        lock (_sync)
        {
            snapshot = _current.Clone();
        }

        var directory = Path.GetDirectoryName(SettingsPath) ??
                        throw new InvalidOperationException("設定檔路徑無效。");
        Directory.CreateDirectory(directory);

        var tempPath = SettingsPath + ".tmp";
        var json = JsonSerializer.Serialize(snapshot, JsonOptions);
        File.WriteAllText(tempPath, json);
        File.Move(tempPath, SettingsPath, true);
    }

    public void Update(Action<AppSettings> update)
    {
        ArgumentNullException.ThrowIfNull(update);

        AppSettings snapshot;
        lock (_sync)
        {
            update(_current);
            Validate(_current);
            snapshot = _current.Clone();
        }

        Save();
        Changed?.Invoke(this, EventArgs.Empty);
    }

    private static void Validate(AppSettings settings)
    {
        if (!Enum.IsDefined(settings.DefaultMode))
        {
            settings.DefaultMode = TransferMode.Copy;
        }

        if (string.IsNullOrWhiteSpace(settings.Hotkey))
        {
            settings.Hotkey = "Ctrl+Alt+Space";
        }
    }

    private void TryBackUpCorruptFile()
    {
        try
        {
            File.Copy(SettingsPath, SettingsPath + ".bad", true);
        }
        catch (Exception)
        {
            // A backup failure must not prevent the application from starting.
        }
    }
}
