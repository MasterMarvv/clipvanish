using System.Globalization;

namespace ClipVanish.Core;

/// <summary>All visible texts. <c>required</c> makes the compiler reject an incomplete language.</summary>
public sealed record Texts
{
    public required string SettingsTitle { get; init; }
    public required string Subtitle { get; init; }
    public required string Shortcuts { get; init; }
    public required string ShortcutsHint { get; init; }
    public required string RestoreDefaults { get; init; }
    public required string PressKeys { get; init; }
    public required string NoShortcut { get; init; }
    public required string RemoveShortcut { get; init; }
    public required string ErrorTaken { get; init; }
    public required string ErrorTakenPrintScreen { get; init; }
    public required string ErrorTakenByLink { get; init; }
    public required string FindOwner { get; init; }
    public required string FindOwnerHint { get; init; }
    public required string FindOwnerRunning { get; init; }
    public required string FoundOwner { get; init; }
    public required string FoundOwners { get; init; }
    public required string FoundNobody { get; init; }
    public required string FoundSuspects { get; init; }
    public required string FoundFree { get; init; }
    public required string FreeShortcuts { get; init; }
    public required string ErrorRecording { get; init; }
    public required string ErrorDuplicate { get; init; }
    public required string ErrorNeedsModifier { get; init; }
    public required string ErrorReserved { get; init; }
    public required string ErrorAltGr { get; init; }
    public required string Delay { get; init; }
    public required string DelayHint { get; init; }
    public required string Deleting { get; init; }
    public required string DeleteAfter { get; init; }
    public required string DeleteAfterHint { get; init; }
    public required string Seconds { get; init; }
    public required string ClearOnLock { get; init; }
    public required string ClearOnLockHint { get; init; }
    public required string Saving { get; init; }
    public required string SaveFiles { get; init; }
    public required string SaveFilesHint { get; init; }
    public required string SaveFolder { get; init; }
    public required string ChooseFolder { get; init; }
    public required string OpenFolder { get; init; }
    public required string FolderIsSynced { get; init; }
    public required string DeleteFiles { get; init; }
    public required string DeleteFilesHint { get; init; }
    public required string DeleteFilesNever { get; init; }
    public required string DeleteFilesAfter { get; init; }
    public required string OneDay { get; init; }
    public required string ManyDays { get; init; }
    public required string ConfirmDeletion { get; init; }
    public required string General { get; init; }
    public required string ShowNotice { get; init; }
    public required string ShowNoticeHint { get; init; }
    public required string Autostart { get; init; }
    public required string AutostartHint { get; init; }
    public required string Language { get; init; }
    public required string LanguageSystem { get; init; }
    public required string Updates { get; init; }
    public required string CheckForUpdates { get; init; }
    public required string CheckForUpdatesHint { get; init; }
    public required string UpdateSearch { get; init; }
    public required string UpdateNow { get; init; }
    public required string UpdateLater { get; init; }
    public required string UpdateCancel { get; init; }
    public required string IgnoreVersion { get; init; }
    public required string UpdateSearching { get; init; }
    public required string UpdateSearchFailed { get; init; }
    public required string UpdateNone { get; init; }
    public required string UpdateAvailable { get; init; }
    public required string UpdateDownloading { get; init; }
    public required string UpdateInstalling { get; init; }
    public required string Privacy { get; init; }
    public required string PrivacyWithFiles { get; init; }
    public required string RegionHelp { get; init; }
    public required string NoticeCopied { get; init; }
    public required string NoticeCopiedAndSaved { get; init; }
    public required string NoticeDeletedIn { get; init; }
    public required string NoticeClipboardClearedIn { get; init; }
    public required string NoticeBothDeletedIn { get; init; }
    public required string NoticeFileFailed { get; init; }
    public required string NoticeFileSaved { get; init; }
    public required string NoticeCaptureFailed { get; init; }
    public required string NoticeClipboardBusy { get; init; }
    public required string NoticeHotkeysTaken { get; init; }
    public required string NoticeSaveFailed { get; init; }
    public required string NoticeWaiting { get; init; }
    public required string NoticeWaitingHint { get; init; }
    public required string NoticeUpdateHint { get; init; }
    public required string NoticeUpdated { get; init; }
    public required string NoticeUpdatedHint { get; init; }
    public required string NoticeUpdateFailed { get; init; }
    public required string NoticeUpdateFailedHint { get; init; }
    public required string NoticeUpdateDamaged { get; init; }
    public required string NoticeUpdateByHand { get; init; }
    public required string NoticeUpdateByHandHint { get; init; }
    public required string MenuCaptureRegion { get; init; }
    public required string MenuCaptureAll { get; init; }
    public required string MenuCaptureDelayed { get; init; }
    public required string MenuClearNow { get; init; }
    public required string MenuUpdate { get; init; }
    public required string MenuSettings { get; init; }
    public required string MenuExit { get; init; }
    public required string TrayIdle { get; init; }
    public required string TrayActive { get; init; }
    public required IReadOnlyDictionary<SnapAction, string> Actions { get; init; }
    public required IReadOnlyDictionary<SnapAction, string> ActionHints { get; init; }
    /// <summary>Key names that differ from the stored English ones.</summary>
    public required IReadOnlyDictionary<string, string> Keys { get; init; }

    /// <summary>To be used after "after".</summary>
    public string Days(int days) => days == 1 ? OneDay : string.Format(ManyDays, days);

    public string Show(Hotkey hotkey, Func<int, string?>? layoutKeyName = null)
    {
        string text = hotkey.ToString();
        string key = hotkey.KeyName;
        string prefix = text[..^key.Length];
        IEnumerable<string> modifiers = prefix.Split('+', StringSplitOptions.RemoveEmptyEntries)
            .Select(m => Keys.GetValueOrDefault(m, m));
        string shown = (hotkey.IsLayoutKey ? layoutKeyName?.Invoke(hotkey.VirtualKey) : null)
            ?? Keys.GetValueOrDefault(key, key);
        return string.Join(" + ", modifiers.Append(shown));
    }

    public static Texts For(string language, CultureInfo system) =>
        (language == "system" ? system.TwoLetterISOLanguageName : language) == "de" ? German : English;

    public static Texts German { get; } = new()
    {
        SettingsTitle = "ClipVanish – Einstellungen",
        Subtitle = "Screenshots, die sich selbst aus der Zwischenablage löschen",
        Shortcuts = "Tastenkombinationen",
        ShortcutsHint = "Feld anklicken und die neue Kombination drücken. Esc bricht ab.",
        RestoreDefaults = "Standard wiederherstellen",
        PressKeys = "Tasten drücken …",
        NoShortcut = "Keine",
        RemoveShortcut = "Kombination entfernen",
        ErrorTaken = "{0} ist schon von einem anderen Programm belegt.",
        ErrorTakenByLink = "{0} ist durch die Verknüpfung „{1}“ belegt. Ändern: Rechtsklick auf die Verknüpfung → Eigenschaften → Tastenkombination. Sie liegt in {2}",
        FindOwner = "Welches Programm ist das?",
        FindOwnerHint = "ClipVanish löst die Kombination dafür einmal aus und beobachtet, wer reagiert.",
        FindOwnerRunning = "Wird gesucht …",
        FoundOwner = "Reagiert hat: {0}. Ändere die Kombination dort oder beende das Programm.",
        FoundOwners = "Reagiert haben: {0}. Eines davon benutzt die Kombination, am ehesten das erste.",
        FoundNobody = "Kein Programm hat sichtbar reagiert. Beende testweise Programme im Infobereich und versuche es dann noch einmal.",
        FoundSuspects = "Kein Programm hat sichtbar reagiert. Diese laufenden Programme benutzen häufig Tastenkombinationen: {0}",
        FoundFree = "Die Kombination ist inzwischen frei. Du kannst sie jetzt festlegen.",
        FreeShortcuts = "Frei wäre:",
        ErrorRecording = "Die Tastatur kann gerade nicht abgefragt werden: {0}",
        ErrorTakenPrintScreen = "Windows belegt die Druck-Taste. Abschalten unter: Windows-Einstellungen → Barrierefreiheit → Tastatur → Bildschirmaufnahme mit der Druck-Taste.",
        ErrorDuplicate = "Diese Kombination ist schon für „{0}“ vergeben.",
        ErrorNeedsModifier = "Bitte zusammen mit Strg, Alt oder der Windows-Taste drücken.",
        ErrorReserved = "Diese Kombination ist für Windows reserviert.",
        ErrorAltGr = "Diese Kombination entspricht AltGr und wird zum Tippen von „{0}“ gebraucht.",
        Delay = "Wartezeit der verzögerten Aufnahme",
        DelayHint = "Zeit, um zum Beispiel ein Menü zu öffnen. Danach wählst du den Bereich wie gewohnt aus.",
        Deleting = "Automatisch löschen",
        DeleteAfter = "Löschen nach",
        DeleteAfterHint = "Längstens 90 Sekunden. Hast du inzwischen etwas anderes kopiert, bleibt das erhalten.",
        Seconds = "{0} Sekunden",
        ClearOnLock = "Beim Sperren sofort löschen",
        ClearOnLockHint = "Sobald der PC gesperrt wird, etwa mit Win + L.",
        Saving = "Als Datei speichern",
        SaveFiles = "Jeden Screenshot auch als Datei speichern",
        SaveFilesHint = "Als PNG im gewählten Ordner.",
        SaveFolder = "Speicherort",
        ChooseFolder = "Ändern …",
        OpenFolder = "Öffnen",
        FolderIsSynced = "Dieser Ordner liegt in OneDrive. Die Dateien werden also in die Cloud übertragen.",
        DeleteFiles = "Dateien löschen",
        DeleteFilesHint = "Nur Screenshots, die ClipVanish in diesem Ordner gespeichert hat. Umbenannte Dateien bleiben.",
        DeleteFilesNever = "Nie",
        DeleteFilesAfter = "Nach {0}",
        OneDay = "1 Tag",
        ManyDays = "{0} Tagen",
        ConfirmDeletion = "In diesem Ordner liegen schon ältere Screenshots von ClipVanish: {0}\n\nSie werden jetzt endgültig gelöscht. Fortfahren?",
        General = "Allgemein",
        ShowNotice = "Hinweis nach der Aufnahme",
        ShowNoticeHint = "Zeigt kurz an, dass der Screenshot kopiert wurde.",
        Autostart = "Mit Windows starten",
        AutostartHint = "ClipVanish läuft dann unauffällig im Infobereich.",
        Language = "Sprache",
        LanguageSystem = "Wie Windows",
        Updates = "Updates",
        CheckForUpdates = "Automatisch nach Updates suchen",
        CheckForUpdatesHint = "Fragt einmal am Tag bei GitHub nach. Installiert wird erst, wenn du zustimmst.",
        UpdateSearch = "Jetzt suchen",
        UpdateNow = "Aktualisieren",
        UpdateLater = "Später",
        UpdateCancel = "Abbrechen",
        IgnoreVersion = "Version ignorieren",
        UpdateSearching = "Wird gesucht …",
        UpdateSearchFailed = "GitHub ist gerade nicht erreichbar.",
        UpdateNone = "ClipVanish ist aktuell.",
        UpdateAvailable = "ClipVanish {0} ist verfügbar",
        UpdateDownloading = "Update wird geladen … {0} %",
        UpdateInstalling = "Update wird installiert …",
        Privacy = "Screenshots werden nie als Datei gespeichert, nie ins Internet gesendet und nicht in den Zwischenablageverlauf (Win + V) aufgenommen.",
        PrivacyWithFiles = "Screenshots werden im gewählten Ordner gespeichert. ClipVanish sendet sie nie ins Internet und nimmt sie nicht in den Zwischenablageverlauf (Win + V) auf.",
        RegionHelp = "Ziehen: Bereich  ·  Klicken: Fenster  ·  Esc: Abbrechen",
        NoticeCopied = "Screenshot kopiert ({0} × {1})",
        NoticeCopiedAndSaved = "Screenshot kopiert und gespeichert ({0} × {1})",
        NoticeClipboardClearedIn = "Zwischenablage wird in {0} Sekunden geleert, die Datei bleibt",
        NoticeBothDeletedIn = "Zwischenablage wird in {0} Sekunden geleert, die Datei nach {1} gelöscht",
        NoticeFileFailed = "Der Screenshot wurde kopiert, aber nicht als Datei gespeichert.",
        NoticeFileSaved = "Als Datei wurde der Screenshot gespeichert.",
        NoticeDeletedIn = "Wird in {0} Sekunden gelöscht",
        NoticeCaptureFailed = "Der Bildschirm konnte nicht aufgenommen werden.",
        NoticeClipboardBusy = "Ein anderes Programm blockiert die Zwischenablage. Bitte noch einmal versuchen.",
        NoticeHotkeysTaken = "Nicht verfügbar: {0}. Zum Ändern hier klicken.",
        NoticeSaveFailed = "Die Einstellungen konnten nicht gespeichert werden.",
        NoticeWaiting = "Aufnahme in {0} …",
        NoticeWaitingHint = "Zum Abbrechen hier klicken",
        NoticeUpdateHint = "Installiert ist {0}. Klicke auf diesen Text, um zu sehen, was neu ist.",
        NoticeUpdated = "ClipVanish wurde auf {0} aktualisiert",
        NoticeUpdatedHint = "Hier klicken, um zu sehen, was neu ist",
        NoticeUpdateFailed = "Das Update konnte nicht installiert werden.",
        NoticeUpdateFailedHint = "Die bisherige Version läuft weiter.",
        NoticeUpdateDamaged = "Die heruntergeladene Datei ist beschädigt.",
        NoticeUpdateByHand = "Bitte lade die neue Version von Hand herunter.",
        NoticeUpdateByHandHint = "ClipVanish kann seine Datei hier nicht ersetzen. Die Download-Seite wird geöffnet.",
        MenuCaptureRegion = "Bereich aufnehmen",
        MenuCaptureAll = "Alle Bildschirme aufnehmen",
        MenuCaptureDelayed = "Bereich in {0} Sekunden aufnehmen",
        MenuClearNow = "Screenshot jetzt löschen",
        MenuUpdate = "Auf Version {0} aktualisieren",
        MenuSettings = "Einstellungen",
        MenuExit = "Beenden",
        TrayIdle = "ClipVanish – bereit",
        TrayActive = "ClipVanish – löscht in {0} s",
        Actions = new Dictionary<SnapAction, string>
        {
            [SnapAction.Region] = "Bereich oder Fenster auswählen",
            [SnapAction.ActiveWindow] = "Aktives Fenster",
            [SnapAction.CurrentMonitor] = "Bildschirm mit dem Mauszeiger",
            [SnapAction.AllMonitors] = "Alle Bildschirme",
            [SnapAction.DelayedRegion] = "Bereich oder Fenster, verzögert",
            [SnapAction.ClearNow] = "Screenshot sofort löschen",
        },
        ActionHints = new Dictionary<SnapAction, string>
        {
            [SnapAction.Region] = "Ziehen für einen Bereich, klicken für ein Fenster",
            [SnapAction.ActiveWindow] = "Das Fenster, in dem du gerade arbeitest",
            [SnapAction.CurrentMonitor] = "Nur dieser eine Monitor",
            [SnapAction.AllMonitors] = "Alles in einem Bild",
            [SnapAction.DelayedRegion] = "Für Menüs und anderes, was sich beim Tastendruck schließt",
            [SnapAction.ClearNow] = "Ohne auf die Zeit zu warten",
        },
        Keys = new Dictionary<string, string>
        {
            ["Ctrl"] = "Strg",
            ["Shift"] = "Umschalt",
            ["PrintScreen"] = "Druck",
            ["Space"] = "Leertaste",
            ["PageUp"] = "Bild auf",
            ["PageDown"] = "Bild ab",
            ["End"] = "Ende",
            ["Home"] = "Pos1",
            ["Left"] = "Links",
            ["Up"] = "Oben",
            ["Right"] = "Rechts",
            ["Down"] = "Unten",
            ["Insert"] = "Einfg",
            ["Delete"] = "Entf",
            ["ScrollLock"] = "Rollen",
            ["NumMultiply"] = "Num ×",
            ["NumAdd"] = "Num +",
            ["NumSubtract"] = "Num −",
            ["NumDecimal"] = "Num ,",
            ["NumDivide"] = "Num ÷",
        },
    };

    public static Texts English { get; } = new()
    {
        SettingsTitle = "ClipVanish – Settings",
        Subtitle = "Screenshots that delete themselves from the clipboard",
        Shortcuts = "Keyboard shortcuts",
        ShortcutsHint = "Click a field and press the new shortcut. Esc cancels.",
        RestoreDefaults = "Restore defaults",
        PressKeys = "Press keys …",
        NoShortcut = "None",
        RemoveShortcut = "Remove shortcut",
        ErrorTaken = "{0} is already used by another program.",
        ErrorTakenByLink = "{0} is used by the shortcut icon “{1}”. To change it, right-click the icon → Properties → Shortcut key. It is located in {2}",
        FindOwner = "Which program is it?",
        FindOwnerHint = "ClipVanish triggers the shortcut once and watches who reacts.",
        FindOwnerRunning = "Searching …",
        FoundOwner = "This program reacted: {0}. Change the shortcut there or close the program.",
        FoundOwners = "These programs reacted: {0}. One of them uses the shortcut, most likely the first.",
        FoundNobody = "No program visibly reacted. Try closing programs in the notification area one by one.",
        FoundSuspects = "No program visibly reacted. These running programs often use shortcuts: {0}",
        FoundFree = "The shortcut is free by now. You can assign it.",
        FreeShortcuts = "Available:",
        ErrorRecording = "The keyboard cannot be read at the moment: {0}",
        ErrorTakenPrintScreen = "Windows is using the Print Screen key. Turn this off in Windows Settings → Accessibility → Keyboard → Use the Print screen key to open screen capture.",
        ErrorDuplicate = "This shortcut is already assigned to “{0}”.",
        ErrorNeedsModifier = "Please combine it with Ctrl, Alt or the Windows key.",
        ErrorReserved = "This shortcut is reserved for Windows.",
        ErrorAltGr = "This shortcut equals AltGr and is needed to type “{0}”.",
        Delay = "Waiting time of the delayed capture",
        DelayHint = "Time to open a menu, for example. Then you select the region as usual.",
        Deleting = "Automatic deletion",
        DeleteAfter = "Delete after",
        DeleteAfterHint = "90 seconds at most. If you have copied something else in the meantime, it is kept.",
        Seconds = "{0} seconds",
        ClearOnLock = "Delete immediately when locking",
        ClearOnLockHint = "As soon as the PC is locked, for example with Win + L.",
        Saving = "Save as file",
        SaveFiles = "Also save every screenshot as a file",
        SaveFilesHint = "As PNG in the chosen folder.",
        SaveFolder = "Location",
        ChooseFolder = "Change …",
        OpenFolder = "Open",
        FolderIsSynced = "This folder is in OneDrive, so the files are transferred to the cloud.",
        DeleteFiles = "Delete files",
        DeleteFilesHint = "Only screenshots that ClipVanish has saved in this folder. Renamed files are kept.",
        DeleteFilesNever = "Never",
        DeleteFilesAfter = "After {0}",
        OneDay = "1 day",
        ManyDays = "{0} days",
        ConfirmDeletion = "This folder already contains older screenshots by ClipVanish: {0}\n\nThey will be deleted permanently now. Continue?",
        General = "General",
        ShowNotice = "Notice after a capture",
        ShowNoticeHint = "Briefly confirms that the screenshot was copied.",
        Autostart = "Start with Windows",
        AutostartHint = "ClipVanish then runs quietly in the notification area.",
        Language = "Language",
        LanguageSystem = "Same as Windows",
        Updates = "Updates",
        CheckForUpdates = "Check for updates automatically",
        CheckForUpdatesHint = "Asks GitHub once a day. Nothing is installed until you agree.",
        UpdateSearch = "Check now",
        UpdateNow = "Update",
        UpdateLater = "Later",
        UpdateCancel = "Cancel",
        IgnoreVersion = "Ignore this version",
        UpdateSearching = "Checking …",
        UpdateSearchFailed = "GitHub cannot be reached at the moment.",
        UpdateNone = "ClipVanish is up to date.",
        UpdateAvailable = "ClipVanish {0} is available",
        UpdateDownloading = "Downloading update … {0} %",
        UpdateInstalling = "Installing update …",
        Privacy = "Screenshots are never saved as a file, never sent over the internet and not added to the clipboard history (Win + V).",
        PrivacyWithFiles = "Screenshots are saved in the chosen folder. ClipVanish never sends them over the internet and does not add them to the clipboard history (Win + V).",
        RegionHelp = "Drag: region  ·  Click: window  ·  Esc: cancel",
        NoticeCopied = "Screenshot copied ({0} × {1})",
        NoticeCopiedAndSaved = "Screenshot copied and saved ({0} × {1})",
        NoticeClipboardClearedIn = "Clipboard is cleared in {0} seconds, the file stays",
        NoticeBothDeletedIn = "Clipboard is cleared in {0} seconds, the file is deleted after {1}",
        NoticeFileFailed = "The screenshot was copied, but not saved as a file.",
        NoticeFileSaved = "The screenshot was saved as a file.",
        NoticeDeletedIn = "Will be deleted in {0} seconds",
        NoticeCaptureFailed = "The screen could not be captured.",
        NoticeClipboardBusy = "Another program is blocking the clipboard. Please try again.",
        NoticeHotkeysTaken = "Not available: {0}. Click here to change it.",
        NoticeSaveFailed = "The settings could not be saved.",
        NoticeWaiting = "Capture in {0} …",
        NoticeWaitingHint = "Click here to cancel",
        NoticeUpdateHint = "You have {0}. Click this text to see what is new.",
        NoticeUpdated = "ClipVanish was updated to {0}",
        NoticeUpdatedHint = "Click here to see what is new",
        NoticeUpdateFailed = "The update could not be installed.",
        NoticeUpdateFailedHint = "The previous version keeps running.",
        NoticeUpdateDamaged = "The downloaded file is damaged.",
        NoticeUpdateByHand = "Please download the new version yourself.",
        NoticeUpdateByHandHint = "ClipVanish cannot replace its file here. The download page is being opened.",
        MenuCaptureRegion = "Capture region",
        MenuCaptureAll = "Capture all screens",
        MenuCaptureDelayed = "Capture region in {0} seconds",
        MenuClearNow = "Delete screenshot now",
        MenuUpdate = "Update to version {0}",
        MenuSettings = "Settings",
        MenuExit = "Exit",
        TrayIdle = "ClipVanish – ready",
        TrayActive = "ClipVanish – deletes in {0} s",
        Actions = new Dictionary<SnapAction, string>
        {
            [SnapAction.Region] = "Select region or window",
            [SnapAction.ActiveWindow] = "Active window",
            [SnapAction.CurrentMonitor] = "Screen with the mouse pointer",
            [SnapAction.AllMonitors] = "All screens",
            [SnapAction.DelayedRegion] = "Region or window, delayed",
            [SnapAction.ClearNow] = "Delete screenshot immediately",
        },
        ActionHints = new Dictionary<SnapAction, string>
        {
            [SnapAction.Region] = "Drag for a region, click for a window",
            [SnapAction.ActiveWindow] = "The window you are working in",
            [SnapAction.CurrentMonitor] = "Only this one monitor",
            [SnapAction.AllMonitors] = "Everything in one image",
            [SnapAction.DelayedRegion] = "For menus and other things that close when you press a key",
            [SnapAction.ClearNow] = "Without waiting for the time to run out",
        },
        Keys = new Dictionary<string, string>
        {
            ["PrintScreen"] = "Print Screen",
            ["PageUp"] = "Page Up",
            ["PageDown"] = "Page Down",
            ["ScrollLock"] = "Scroll Lock",
            ["NumMultiply"] = "Num ×",
            ["NumAdd"] = "Num +",
            ["NumSubtract"] = "Num −",
            ["NumDecimal"] = "Num .",
            ["NumDivide"] = "Num ÷",
        },
    };
}
