using FileBox.Models;

namespace FileBox.Services;

public interface ISettingsService
{
    string SettingsPath { get; }

    AppSettings Current { get; }

    event EventHandler? Changed;

    AppSettings Load();

    void Save();

    void Update(Action<AppSettings> update);
}
