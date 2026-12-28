using System.ComponentModel;
using System.IO;
using System.Reflection;
using ClipVanish.Core;
using ClipVanish.Platform;

namespace ClipVanish.Ui;

/// <summary>Every change is applied and saved at once, as in the Windows settings.</summary>
internal sealed class SettingsViewModel : INotifyPropertyChanged
{
    private readonly AppController _controller;
    private readonly Action _languageChanged;
    private readonly Func<string, bool> _confirm;

    public SettingsViewModel(AppController controller, Action languageChanged, Func<string, bool> confirm)
    {
        _controller = controller;
        _languageChanged = languageChanged;
        _confirm = confirm;
        T = controller.Texts;
        Rows = Enum.GetValues<SnapAction>().Select(action => new HotkeyRow(controller, T, action)).ToList();
        Languages = [new("system", T.LanguageSystem), new("de", "Deutsch"), new("en", "English")];
        Delays = Choices([3, 5, 10], DelaySeconds, seconds => string.Format(T.Seconds, seconds));
        FileAges = Choices([0, 1, 7, 14, 30, 90, 365], DeleteFilesAfterDays,
            days => days == 0 ? T.DeleteFilesNever : string.Format(T.DeleteFilesAfter, T.Days(days)));
    }

    public event PropertyChangedEventHandler? PropertyChanged;

    public Texts T { get; }
    public IReadOnlyList<HotkeyRow> Rows { get; }
    public IReadOnlyList<KeyValuePair<string, string>> Languages { get; }
    public IReadOnlyList<KeyValuePair<int, string>> Delays { get; }
    public IReadOnlyList<KeyValuePair<int, string>> FileAges { get; }
    public string Version { get; } = "Version " + Assembly.GetExecutingAssembly()
        .GetCustomAttribute<AssemblyInformationalVersionAttribute>()?.InformationalVersion;

    /// <summary>Includes the current value, which may come from a hand-edited file.</summary>
    private static List<KeyValuePair<int, string>> Choices(IEnumerable<int> values, int current, Func<int, string> name) =>
        values.Append(current).Distinct().Order().Select(value => KeyValuePair.Create(value, name(value))).ToList();

    public int MinSeconds => AppSettings.MinSeconds;
    public int MaxSeconds => AppSettings.MaxSeconds;
    public string SecondsText => string.Format(T.Seconds, Seconds);

    public int Seconds
    {
        get => _controller.Settings.ClearAfterSeconds;
        set
        {
            if (value == Seconds) return;
            _controller.Change(_controller.Settings with { ClearAfterSeconds = value });
            Notify(nameof(Seconds));
            Notify(nameof(SecondsText));
        }
    }

    public bool ClearOnLock
    {
        get => _controller.Settings.ClearOnLock;
        set => _controller.Change(_controller.Settings with { ClearOnLock = value });
    }

    public bool SaveToFolder
    {
        get => _controller.Settings.SaveToFolder;
        set => ChangeFiles(settings => settings with { SaveToFolder = value });
    }

    public string SaveFolder => _controller.SaveFolder;

    public void SetSaveFolder(string folder) => ChangeFiles(settings => settings with { SaveFolder = folder });

    public int DeleteFilesAfterDays
    {
        get => _controller.Settings.DeleteFilesAfterDays;
        set
        {
            if (value != DeleteFilesAfterDays) ChangeFiles(settings => settings with { DeleteFilesAfterDays = value });
        }
    }

    /// <summary>Asks first if the change would delete files right away.</summary>
    private async void ChangeFiles(Func<AppSettings, AppSettings> change)
    {
        AppSettings next = change(_controller.Settings);
        int count = 0;
        if (next is { SaveToFolder: true, DeleteFilesAfterDays: > 0 })
            count = await Task.Run(() => ScreenshotFile
                .FindExpired(AppController.FolderFor(next), DateTime.UtcNow, next.DeleteFilesAfterDays).Count);
        if (count == 0 || _confirm(string.Format(T.ConfirmDeletion, count)))
            _controller.Change(change(_controller.Settings));
        // Also after "no", so that the window shows the old value again.
        foreach (string property in new[] { nameof(SaveToFolder), nameof(SaveFolder), nameof(FolderIsSynced), nameof(DeleteFilesAfterDays), nameof(Privacy) })
            Notify(property);
    }

    public int DelaySeconds
    {
        get => _controller.Settings.DelaySeconds;
        set => _controller.Change(_controller.Settings with { DelaySeconds = value });
    }

    /// <summary>Windows often moves "Pictures" to OneDrive without the user noticing.</summary>
    public bool FolderIsSynced =>
        new[] { "OneDrive", "OneDriveConsumer", "OneDriveCommercial" }
            .Select(Environment.GetEnvironmentVariable)
            .Any(root => !string.IsNullOrEmpty(root)
                && (SaveFolder + '\\').StartsWith(root.TrimEnd('\\') + '\\', StringComparison.OrdinalIgnoreCase));

    public string Privacy => SaveToFolder ? T.PrivacyWithFiles : T.Privacy;

    public bool ShowNotice
    {
        get => _controller.Settings.ShowNotice;
        set => _controller.Change(_controller.Settings with { ShowNotice = value });
    }

    public bool StartWithWindows
    {
        get => Autostart.IsEnabled;
        set
        {
            Autostart.Set(value);
            Notify(nameof(StartWithWindows));
        }
    }

    public bool CheckForUpdates
    {
        get => _controller.Settings.CheckForUpdates;
        set
        {
            _controller.Change(_controller.Settings with { CheckForUpdates = value });
            _controller.Updates.SearchIfDue();
        }
    }

    public string UpdateStatus => _controller.Updates switch
    {
        { State: UpdateState.Searching } => T.UpdateSearching,
        { State: UpdateState.Downloading, Percent: int percent } => string.Format(T.UpdateDownloading, percent),
        { State: UpdateState.Installing } => T.UpdateInstalling,
        // Still true if a later search has failed.
        { Found: { } release } => string.Format(T.UpdateAvailable, release.Version),
        { State: UpdateState.UpToDate } => T.UpdateNone,
        { State: UpdateState.SearchFailed } => T.UpdateSearchFailed,
        _ => "",
    };

    public bool HasUpdateStatus => UpdateStatus.Length > 0;

    public string UpdateAction => _controller.Updates switch
    {
        { State: UpdateState.Downloading } => T.UpdateCancel,
        { Found: not null } => T.UpdateNow,
        _ => T.UpdateSearch,
    };

    public bool CanUpdate => _controller.Updates.State is not (UpdateState.Searching or UpdateState.Installing);

    public bool CanIgnoreUpdate => !_controller.Updates.IsBusy && _controller.Updates.Offer is not null;

    public async void RunUpdateAction()
    {
        Updater updates = _controller.Updates;
        if (updates.State == UpdateState.Downloading) updates.Cancel();
        else if (updates.Found is not null) updates.Install();
        else await updates.SearchAsync();
    }

    public void RefreshUpdate()
    {
        foreach (string property in new[] { nameof(UpdateStatus), nameof(HasUpdateStatus), nameof(UpdateAction), nameof(CanUpdate), nameof(CanIgnoreUpdate) })
            Notify(property);
    }

    public string Language
    {
        get => _controller.Settings.Language;
        set
        {
            if (value is null || value == Language) return;
            _controller.Change(_controller.Settings with { Language = value });
            _languageChanged();
        }
    }

    public void RefreshRows()
    {
        foreach (HotkeyRow row in Rows) row.Refresh();
    }

    private void Notify(string property) => PropertyChanged?.Invoke(this, new PropertyChangedEventArgs(property));
}

internal sealed record Suggestion(HotkeyRow Row, Hotkey Hotkey, string Text);

internal sealed class HotkeyRow : INotifyPropertyChanged
{
    private readonly AppController _controller;
    private readonly Texts _texts;
    private Hotkey? _taken;

    public HotkeyRow(AppController controller, Texts texts, SnapAction action)
    {
        _controller = controller;
        _texts = texts;
        Action = action;
        Refresh();
    }

    public event PropertyChangedEventHandler? PropertyChanged;

    public SnapAction Action { get; }
    public string Title => _texts.Actions[Action];
    public string Hint => _texts.ActionHints[Action];
    public string RemoveText => _texts.RemoveShortcut;
    public string FindText => _texts.FindOwner;
    public string FindHint => _texts.FindOwnerHint;
    public string SuggestionsText => _texts.FreeShortcuts;
    public string Display { get; private set; } = "";
    public string? Error { get; private set; }
    public bool HasError => Error is not null;
    /// <summary>What is known about the program that uses the shortcut.</summary>
    public string? Finding { get; private set; }
    public bool HasFinding => Finding is not null;
    public bool CanFind => _taken is not null && !HasFinding;
    /// <summary>Free shortcuts, offered when the wanted one is taken.</summary>
    public IReadOnlyList<Suggestion> Suggestions { get; private set; } = [];
    public bool HasSuggestions => Suggestions.Count > 0;
    public bool HasHotkey { get; private set; }

    public void Refresh()
    {
        Hotkey? hotkey = _controller.Settings.HotkeyFor(Action);
        HasHotkey = hotkey is not null;
        Display = hotkey is { } set ? _controller.Show(set) : _texts.NoShortcut;
        ShowError(null);
        if (hotkey is { } refused && _controller.RefusedHotkeys.Contains(Action))
            ShowTaken(refused, _controller.TakenMessage(refused));
    }

    public void StartRecording()
    {
        Display = _texts.PressKeys;
        ShowError(null);
    }

    public void ShowError(string? message)
    {
        _taken = null;
        Finding = null;
        Suggestions = [];
        Error = message;
        NotifyAll();
    }

    public async void ShowTaken(Hotkey hotkey, string message)
    {
        ShowError(message);
        _taken = hotkey;
        Suggestions = _controller.SuggestInsteadOf(hotkey).Select(free => new Suggestion(this, free, _controller.Show(free))).ToList();
        NotifyAll();

        // Shortcut files can be checked without side effects, so this happens right away.
        string? link = await Task.Run(() => HotkeyOwner.FindShellLink(hotkey));
        if (link is null || _taken != hotkey || HasFinding) return;
        _taken = null;
        Error = string.Format(_texts.ErrorTakenByLink, _controller.Show(hotkey), Path.GetFileNameWithoutExtension(link), Path.GetDirectoryName(link));
        NotifyAll();
    }

    public async Task FindOwnerAsync()
    {
        if (_taken is not { } hotkey) return;
        if (_controller.IsFree(hotkey))
        {
            if (_controller.Settings.HotkeyFor(Action) == hotkey)
            {
                // It is already assigned here and only had to wait.
                _controller.RetryRefusedHotkeys();
                Refresh();
                return;
            }
            Error = null;
            Suggestions = [];
            Finding = _texts.FoundFree;
            NotifyAll();
            return;
        }
        Finding = _texts.FindOwnerRunning;
        NotifyAll();
        IReadOnlyList<string> owners = await HotkeyOwner.ObserveAsync(hotkey);
        // The user may have started something else in this row.
        if (_taken != hotkey) return;
        Finding = owners.Count switch
        {
            0 => HotkeyOwner.RunningSuspects() is { Count: > 0 } suspects
                ? string.Format(_texts.FoundSuspects, string.Join(", ", suspects))
                : _texts.FoundNobody,
            1 => string.Format(_texts.FoundOwner, owners[0]),
            _ => string.Format(_texts.FoundOwners, string.Join(", ", owners)),
        };
        NotifyAll();
    }

    private void NotifyAll() => PropertyChanged?.Invoke(this, new PropertyChangedEventArgs(null));
}
