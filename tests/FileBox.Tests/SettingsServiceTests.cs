using FileBox.Models;
using FileBox.Services;

namespace FileBox.Tests;

public sealed class SettingsServiceTests
{
    [Fact]
    public void Load_UsesDefaultsWhenFileDoesNotExist()
    {
        using var directory = new TestDirectory();
        var settingsPath = Path.Combine(directory.Path, "settings.json");
        var service = new SettingsService(settingsPath);

        var settings = service.Load();

        Assert.Equal(TransferMode.Copy, settings.DefaultMode);
        Assert.True(settings.KeepAfterCopy);
        Assert.False(settings.AutoStart);
        Assert.False(settings.SendToPromptShown);
        Assert.Equal("Ctrl+Alt+Space", settings.Hotkey);
        Assert.False(File.Exists(settingsPath));
    }

    [Fact]
    public void Load_BacksUpCorruptJsonAndReturnsDefaults()
    {
        using var directory = new TestDirectory();
        var settingsPath = Path.Combine(directory.Path, "settings.json");
        File.WriteAllText(settingsPath, "{ invalid-json");
        var service = new SettingsService(settingsPath);

        var settings = service.Load();

        Assert.True(File.Exists(settingsPath + ".bad"));
        Assert.Equal("{ invalid-json", File.ReadAllText(settingsPath + ".bad"));
    }

    [Fact]
    public void Update_RoundTripsAllP02FieldsWithoutLeavingTempFile()
    {
        using var directory = new TestDirectory();
        var settingsPath = Path.Combine(directory.Path, "settings.json");
        var service = new SettingsService(settingsPath);
        _ = service.Load();

        service.Update(settings =>
        {
            settings.DefaultMode = TransferMode.Move;
            settings.KeepAfterCopy = false;
            settings.AutoStart = true;
            settings.SendToPromptShown = true;
            settings.Hotkey = "Ctrl+Alt+Space";
        });

        var reloaded = new SettingsService(settingsPath).Load();

        Assert.Equal(TransferMode.Move, reloaded.DefaultMode);
        Assert.False(reloaded.KeepAfterCopy);
        Assert.True(reloaded.AutoStart);
        Assert.True(reloaded.SendToPromptShown);
        Assert.False(File.Exists(settingsPath + ".tmp"));
        Assert.Contains("\"defaultMode\": \"move\"", File.ReadAllText(settingsPath));
        var json = File.ReadAllText(settingsPath);
        Assert.DoesNotContain("shelfEdge", json, StringComparison.OrdinalIgnoreCase);
        Assert.DoesNotContain("shelfTop", json, StringComparison.OrdinalIgnoreCase);
    }

    [Fact]
    public void Load_NormalizesOutOfRangeValues()
    {
        using var directory = new TestDirectory();
        var settingsPath = Path.Combine(directory.Path, "settings.json");
        File.WriteAllText(
            settingsPath,
            """
            {
              "defaultMode": "unknown",
              "shelfEdge": "diagonal",
              "hotkey": ""
            }
            """);
        var service = new SettingsService(settingsPath);

        var settings = service.Load();

        Assert.Equal(TransferMode.Copy, settings.DefaultMode);
        Assert.Equal("Ctrl+Alt+Space", settings.Hotkey);
    }
}
