using System.Text.Encodings.Web;
using System.Text.Json;
using System.Text.Json.Serialization;

namespace ClipVanish.Core;

public enum SnapAction
{
    Region,
    ActiveWindow,
    CurrentMonitor,
    AllMonitors,
    DelayedRegion,
    ClearNow,
}

public sealed record AppSettings
{
    public const int MinSeconds = 5;
    /// <summary>Upper limit by design: no screenshot stays longer than this.</summary>
    public const int MaxSeconds = 90;

    public int ClearAfterSeconds { get; init; } = MaxSeconds;
    public bool ClearOnLock { get; init; } = true;
    public bool ShowNotice { get; init; } = true;
    /// <summary>Off by default, because files stay longer than the clipboard.</summary>
    public bool SaveToFolder { get; init; }
    /// <summary>Empty means the default folder, see <see cref="ScreenshotFile.FolderFor"/>.</summary>
    public string SaveFolder { get; init; } = "";
    /// <summary>0 means never.</summary>
    public int DeleteFilesAfterDays { get; init; }
    /// <summary>Waiting time of <see cref="SnapAction.DelayedRegion"/>.</summary>
    public int DelaySeconds { get; init; } = 5;
    /// <summary>Asks GitHub for a new version once a day.</summary>
    public bool CheckForUpdates { get; init; } = true;
    /// <summary>No notice about this version and older ones. Empty means none is ignored.</summary>
    public string IgnoredVersion { get; init; } = "";
    /// <summary><c>system</c>, <c>de</c> or <c>en</c>.</summary>
    public string Language { get; init; } = "system";
    /// <summary>An empty text means that the action has no shortcut.</summary>
    public IReadOnlyDictionary<SnapAction, string> Hotkeys { get; init; } = DefaultHotkeys;

    public static IReadOnlyDictionary<SnapAction, string> DefaultHotkeys { get; } =
        new Dictionary<SnapAction, string>
        {
            [SnapAction.Region] = "Ctrl+PrintScreen",
            [SnapAction.ActiveWindow] = "Ctrl+Alt+PrintScreen",
            [SnapAction.CurrentMonitor] = "Ctrl+Shift+PrintScreen",
            [SnapAction.AllMonitors] = "",
            [SnapAction.DelayedRegion] = "",
            [SnapAction.ClearNow] = "",
        };

    public Hotkey? HotkeyFor(SnapAction action) =>
        Hotkey.TryParse(Hotkeys.GetValueOrDefault(action), out Hotkey hotkey) ? hotkey : null;

    public AppSettings WithHotkey(SnapAction action, Hotkey? hotkey) =>
        this with
        {
            Hotkeys = new Dictionary<SnapAction, string>(Hotkeys) { [action] = hotkey?.ToString() ?? "" },
        };

    /// <summary>Replaces everything a hand-edited or outdated file may have got wrong.</summary>
    public AppSettings Normalize()
    {
        var hotkeys = new Dictionary<SnapAction, string>();
        var used = new HashSet<Hotkey>();
        foreach (SnapAction action in Enum.GetValues<SnapAction>())
        {
            string text = Hotkeys?.GetValueOrDefault(action) ?? DefaultHotkeys[action];
            bool usable = Hotkey.TryParse(text, out Hotkey hotkey)
                && hotkey.Check() == HotkeyProblem.None
                && used.Add(hotkey);
            hotkeys[action] = usable ? hotkey.ToString() : "";
        }
        return this with
        {
            ClearAfterSeconds = Math.Clamp(ClearAfterSeconds, MinSeconds, MaxSeconds),
            SaveFolder = SaveFolder ?? "",
            DeleteFilesAfterDays = Math.Clamp(DeleteFilesAfterDays, 0, 3650),
            DelaySeconds = Math.Clamp(DelaySeconds, 2, 30),
            IgnoredVersion = Release.ParseVersion(IgnoredVersion)?.ToString() ?? "",
            Language = Language is "de" or "en" ? Language : "system",
            Hotkeys = hotkeys,
        };
    }
}

public sealed class SettingsStore(string path)
{
    private static readonly JsonSerializerOptions Options = new()
    {
        WriteIndented = true,
        // Otherwise "+" is written as "\u002B", which nobody wants to edit by hand.
        Encoder = JavaScriptEncoder.UnsafeRelaxedJsonEscaping,
        PropertyNamingPolicy = JsonNamingPolicy.CamelCase,
        ReadCommentHandling = JsonCommentHandling.Skip,
        AllowTrailingCommas = true,
        Converters = { new JsonStringEnumConverter(JsonNamingPolicy.CamelCase) },
    };

    /// <summary>Never throws. An unreadable file is kept as <c>.broken</c> and replaced by defaults.</summary>
    public AppSettings Load()
    {
        if (!File.Exists(path)) return new AppSettings();
        try
        {
            return (JsonSerializer.Deserialize<AppSettings>(File.ReadAllText(path), Options) ?? new AppSettings())
                .Normalize();
        }
        catch (Exception e) when (e is JsonException or NotSupportedException)
        {
            try { File.Copy(path, path + ".broken", overwrite: true); }
            catch (Exception copy) when (copy is IOException or UnauthorizedAccessException) { }
            return new AppSettings();
        }
        catch (Exception e) when (e is IOException or UnauthorizedAccessException)
        {
            return new AppSettings();
        }
    }

    public void Save(AppSettings settings)
    {
        Directory.CreateDirectory(Path.GetDirectoryName(Path.GetFullPath(path))!);
        string temp = path + ".tmp";
        File.WriteAllText(temp, JsonSerializer.Serialize(settings, Options));
        File.Move(temp, path, overwrite: true);
    }
}
