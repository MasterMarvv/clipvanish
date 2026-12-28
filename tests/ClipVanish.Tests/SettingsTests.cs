using ClipVanish.Core;

namespace ClipVanish.Tests;

public sealed class SettingsTests : IDisposable
{
    private readonly string _folder = Path.Combine(Path.GetTempPath(), "clipvanish-" + Guid.NewGuid());
    private string File => Path.Combine(_folder, "settings.json");

    public void Dispose()
    {
        if (Directory.Exists(_folder)) Directory.Delete(_folder, recursive: true);
    }

    private AppSettings LoadText(string json)
    {
        Directory.CreateDirectory(_folder);
        System.IO.File.WriteAllText(File, json);
        return new SettingsStore(File).Load();
    }

    [Fact]
    public void DefaultsAreValid()
    {
        AppSettings settings = new SettingsStore(File).Load();
        Assert.Equal(90, settings.ClearAfterSeconds);
        Assert.False(settings.SaveToFolder);
        Assert.Equal(0, settings.DeleteFilesAfterDays);
        Assert.True(settings.CheckForUpdates);
        Assert.Equal("", settings.IgnoredVersion);
        Assert.Equal(AppSettings.DefaultHotkeys, settings.Normalize().Hotkeys);
    }

    [Fact]
    public void SavesAndLoads()
    {
        Hotkey.TryParse("Ctrl+Shift+X", out Hotkey hotkey);
        AppSettings saved = (new AppSettings { ClearAfterSeconds = 30, ClearOnLock = false, Language = "en", SaveToFolder = true, SaveFolder = _folder, DeleteFilesAfterDays = 30, DelaySeconds = 3, CheckForUpdates = false, IgnoredVersion = "1.2.3" })
            .WithHotkey(SnapAction.Region, hotkey)
            .WithHotkey(SnapAction.ActiveWindow, null);
        var store = new SettingsStore(File);
        store.Save(saved);
        AppSettings loaded = store.Load();

        Assert.Equal(30, loaded.ClearAfterSeconds);
        Assert.False(loaded.ClearOnLock);
        Assert.Equal("en", loaded.Language);
        Assert.True(loaded.SaveToFolder);
        Assert.Equal(_folder, loaded.SaveFolder);
        Assert.Equal(30, loaded.DeleteFilesAfterDays);
        Assert.Equal(3, loaded.DelaySeconds);
        Assert.False(loaded.CheckForUpdates);
        Assert.Equal("1.2.3", loaded.IgnoredVersion);
        Assert.Equal(hotkey, loaded.HotkeyFor(SnapAction.Region));
        Assert.Null(loaded.HotkeyFor(SnapAction.ActiveWindow));
    }

    [Theory]
    [InlineData(0, 5)]
    [InlineData(-3, 5)]
    [InlineData(45, 45)]
    [InlineData(91, 90)]
    [InlineData(int.MaxValue, 90)]
    public void NeverAllowsMoreThan90Seconds(int written, int expected) =>
        Assert.Equal(expected, LoadText($$"""{ "clearAfterSeconds": {{written}} }""").ClearAfterSeconds);

    [Theory]
    [InlineData(-1, 0)]
    [InlineData(3, 3)]
    [InlineData(int.MaxValue, 3650)]
    public void NegativeDaysMeanNever(int written, int expected) =>
        Assert.Equal(expected, LoadText($$"""{ "deleteFilesAfterDays": {{written}} }""").DeleteFilesAfterDays);

    /// <summary>Files written by version 0.3.0 know neither the new action nor the new settings.</summary>
    [Fact]
    public void ReadsOlderFile()
    {
        AppSettings settings = LoadText("""{ "saveToFolder": true, "hotkeys": { "region": "Ctrl+Shift+S" } }""");
        Assert.Equal("Ctrl+Shift+S", settings.Hotkeys[SnapAction.Region]);
        Assert.Null(settings.HotkeyFor(SnapAction.DelayedRegion));
        Assert.Equal(0, settings.DeleteFilesAfterDays);
        Assert.Equal(5, settings.DelaySeconds);
        Assert.True(settings.CheckForUpdates);
    }

    [Fact]
    public void DropsInvalidAndDuplicateHotkeys()
    {
        AppSettings settings = LoadText("""
            { "hotkeys": { "region": "Ctrl+Shift+S", "activeWindow": "Ctrl+Shift+S", "currentMonitor": "A", "allMonitors": "???" } }
            """);
        Assert.NotNull(settings.HotkeyFor(SnapAction.Region));
        Assert.Null(settings.HotkeyFor(SnapAction.ActiveWindow));
        Assert.Null(settings.HotkeyFor(SnapAction.CurrentMonitor));
        Assert.Null(settings.HotkeyFor(SnapAction.AllMonitors));
    }

    [Theory]
    [InlineData("not json")]
    [InlineData("")]
    [InlineData("""{ "hotkeys": { "unknownAction": "Ctrl+A" } }""")]
    [InlineData("""{ "clearAfterSeconds": "many" }""")]
    public void KeepsBrokenFileAndUsesDefaults(string content)
    {
        Assert.Equal(90, LoadText(content).ClearAfterSeconds);
        Assert.Equal(content, System.IO.File.ReadAllText(File + ".broken"));
    }

    [Theory]
    [InlineData("null")]
    [InlineData("""{ "hotkeys": null, "language": null, "saveFolder": null, "ignoredVersion": null }""")]
    public void SurvivesNulls(string content)
    {
        AppSettings settings = LoadText(content);
        Assert.Equal("system", settings.Language);
        Assert.Equal("", settings.SaveFolder);
        Assert.Equal("", settings.IgnoredVersion);
        Assert.NotNull(settings.HotkeyFor(SnapAction.Region));
    }
}
