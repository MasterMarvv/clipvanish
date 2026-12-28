using System.ComponentModel;
using System.Diagnostics;
using System.Drawing;
using System.Globalization;
using System.IO;
using System.Runtime.InteropServices;
using System.Windows;
using System.Windows.Interop;
using System.Windows.Threading;
using Microsoft.Win32;
using ClipVanish.Capture;
using ClipVanish.Core;
using ClipVanish.Platform;
using ClipVanish.Ui;

namespace ClipVanish;

/// <summary>Connects shortcuts, capture, clipboard and user interface. Everything runs on the UI thread.</summary>
internal sealed class AppController : IDisposable
{
    private static readonly TimeSpan TickInterval = TimeSpan.FromMilliseconds(250);
    private static readonly TimeSpan BusyRetryInterval = TimeSpan.FromMilliseconds(50);

    private readonly Application _app;
    private readonly SettingsStore _store = new(Path.Combine(
        Environment.GetFolderPath(Environment.SpecialFolder.ApplicationData), "ClipVanish", "settings.json"));
    private readonly HwndSource _messages;
    private readonly ClipboardGuard _clipboard;
    private readonly HotkeyRegistrar _hotkeys;
    private readonly Countdown _countdown = new(() => (long)Native.GetTickCount64());
    private readonly DispatcherTimer _timer = new(DispatcherPriority.Send);
    private readonly TrayIcon _tray;
    private readonly DispatcherTimer _hourly = new() { Interval = TimeSpan.FromHours(1) };
    private readonly NoticeWindow _notice = new();
    private readonly NoticeWindow _waitingNotice = new();
    private SettingsWindow? _settingsWindow;
    private bool _capturing;
    private CancellationTokenSource? _waiting;
    private Task _saving = Task.CompletedTask;

    public AppController(Application app)
    {
        _app = app;
        Settings = _store.Load();

        _messages = new HwndSource(new HwndSourceParameters("ClipVanish") { ParentWindow = Native.HWND_MESSAGE, WindowStyle = 0 });
        _messages.AddHook(OnMessage);
        _clipboard = new ClipboardGuard(_messages.Handle);
        _hotkeys = new HotkeyRegistrar(_messages.Handle);
        Updates = new Updater(this, _app.Shutdown);
        Updates.Changed += UpdateTray;
        _tray = new TrayIcon(OpenSettings, Run, Updates.Install, _app.Shutdown);
        _timer.Tick += (_, _) => Tick();
        _hourly.Tick += (_, _) =>
        {
            DeleteOldFiles();
            Updates.SearchIfDue();
        };
    }

    public AppSettings Settings { get; private set; }

    public Updater Updates { get; }

    public bool IsCapturing => _capturing || _waiting is not null;

    public Texts Texts => Texts.For(Settings.Language, CultureInfo.CurrentUICulture);

    public string SaveFolder => FolderFor(Settings);

    public static string FolderFor(AppSettings settings) => ScreenshotFile.FolderFor(settings,
        Environment.GetFolderPath(Environment.SpecialFolder.MyPictures, Environment.SpecialFolderOption.DoNotVerify));

    public IReadOnlySet<SnapAction> RefusedHotkeys => _hotkeys.Refused;

    /// <param name="updated">See <see cref="Updater.Start"/>.</param>
    public void Start(bool openSettings, bool? updated)
    {
        Native.AddClipboardFormatListener(_messages.Handle);
        SystemEvents.SessionSwitch += OnSessionSwitch;
        Autostart.RepairPath();
        UpdateTray();
        _hotkeys.Apply(Settings);
        AdoptLeftover();
        DeleteOldFiles();
        _hourly.Start();

        if (openSettings) OpenSettings();
        else if (_hotkeys.Refused.Count > 0) ShowRefusedHotkeys();
        Updates.Start(updated);
    }

    // --- Shortcuts and settings ---------------------------------------------------------------

    /// <summary>While a new shortcut is recorded, the existing ones must not fire.</summary>
    public void PauseHotkeys() => _hotkeys.Release();

    public void ResumeHotkeys() => _hotkeys.Apply(Settings);

    /// <summary>Checks a new shortcut. Call between <see cref="PauseHotkeys"/> and <see cref="ResumeHotkeys"/>.</summary>
    /// <param name="taken">True if another program has the shortcut.</param>
    /// <returns>An error message, or null if the shortcut can be used.</returns>
    public string? Validate(SnapAction action, Hotkey hotkey, out bool taken)
    {
        taken = false;
        switch (hotkey.Check())
        {
            case HotkeyProblem.NeedsModifier: return Texts.ErrorNeedsModifier;
            case HotkeyProblem.Reserved: return Texts.ErrorReserved;
        }
        foreach (SnapAction other in Enum.GetValues<SnapAction>())
            if (other != action && Settings.HotkeyFor(other) == hotkey)
                return string.Format(Texts.ErrorDuplicate, Texts.Actions[other]);
        if (KeyboardLayout.AltGrCharacter(hotkey) is { } character)
            return string.Format(Texts.ErrorAltGr, character);
        taken = !_hotkeys.IsFree(hotkey);
        return taken ? TakenMessage(hotkey) : null;
    }

    public string TakenMessage(Hotkey hotkey) =>
        hotkey == new Hotkey(HotkeyModifiers.None, Hotkey.VkPrintScreen)
            ? Texts.ErrorTakenPrintScreen
            : string.Format(Texts.ErrorTaken, Show(hotkey));

    public string Show(Hotkey hotkey) => Texts.Show(hotkey, KeyboardLayout.KeyName);

    public bool IsFree(Hotkey hotkey) => _hotkeys.IsFree(hotkey);

    /// <summary>Up to three shortcuts that can be used instead of one that is taken.</summary>
    public IReadOnlyList<Hotkey> SuggestInsteadOf(Hotkey taken) =>
        HotkeySuggestions.For(taken)
            .Where(hotkey => !Enum.GetValues<SnapAction>().Any(action => Settings.HotkeyFor(action) == hotkey)
                && KeyboardLayout.AltGrCharacter(hotkey) is null
                && _hotkeys.IsFree(hotkey))
            .Take(3).ToList();

    /// <summary>Tries refused shortcuts again, because the other program may have been closed.</summary>
    /// <returns>True if something has changed.</returns>
    public bool RetryRefusedHotkeys()
    {
        int before = _hotkeys.Refused.Count;
        if (before == 0) return false;
        _hotkeys.Apply(Settings);
        return _hotkeys.Refused.Count != before;
    }

    public void Change(AppSettings settings)
    {
        AppSettings before = Settings;
        Settings = settings.Normalize();
        _hotkeys.Apply(Settings);
        UpdateTray();
        if ((before.SaveToFolder, before.SaveFolder, before.DeleteFilesAfterDays)
            != (Settings.SaveToFolder, Settings.SaveFolder, Settings.DeleteFilesAfterDays)) DeleteOldFiles();
        try
        {
            _store.Save(Settings);
        }
        catch (Exception e) when (e is IOException or UnauthorizedAccessException)
        {
            _notice.Show(Texts.NoticeSaveFailed, e.Message, isError: true);
        }
    }

    public void OpenSettings()
    {
        if (_settingsWindow is null)
        {
            _settingsWindow = new SettingsWindow(this);
            _settingsWindow.Closed += (_, _) => _settingsWindow = null;
        }
        _settingsWindow.Show();
        if (_settingsWindow.WindowState == WindowState.Minimized) _settingsWindow.WindowState = WindowState.Normal;
        _settingsWindow.Activate();
    }

    private void ShowRefusedHotkeys()
    {
        string names = string.Join(", ", _hotkeys.Refused
            .Select(action => Show(Settings.HotkeyFor(action)!.Value)));
        _notice.Show("ClipVanish", string.Format(Texts.NoticeHotkeysTaken, names), isError: true, OpenSettings);
    }

    // --- Capture ------------------------------------------------------------------------------

    private async void Run(SnapAction action)
    {
        if (action == SnapAction.ClearNow)
        {
            ClearNow();
            return;
        }
        bool wasWaiting = StopWaiting();
        if (_capturing) return;
        // Pressing the shortcut a second time cancels.
        if (action == SnapAction.DelayedRegion && (wasWaiting || !await WaitAsync())) return;
        if (_capturing) return;
        _capturing = true;
        try
        {
            await CaptureAsync(action);
        }
        catch (Exception e) when (e is Win32Exception or ExternalException or OutOfMemoryException or ArgumentException)
        {
            _notice.Show(Texts.NoticeCaptureFailed, e.Message, isError: true);
        }
        finally
        {
            _capturing = false;
            // An idle tray program would otherwise keep the image in memory for hours.
            GC.Collect(GC.MaxGeneration, GCCollectionMode.Aggressive, blocking: true, compacting: true);
        }
    }

    /// <returns>False if the user cancelled or started another capture.</returns>
    private async Task<bool> WaitAsync()
    {
        using var waiting = new CancellationTokenSource();
        _waiting = waiting;
        int seconds = Settings.DelaySeconds;
        // The countdown appears in the same place.
        Updates.HideNotice();
        _waitingNotice.Show(string.Format(Texts.NoticeWaiting, seconds), Texts.NoticeWaitingHint, isError: false,
            () => StopWaiting(), untilHidden: true);
        try
        {
            while (--seconds > 0)
            {
                await Task.Delay(1000, waiting.Token);
                // Only the text: showing it again could cover the menu that has just been opened.
                _waitingNotice.SetHeading(string.Format(Texts.NoticeWaiting, seconds));
            }
            await Task.Delay(600, waiting.Token);
            // Early enough to have disappeared from the screen when it is captured.
            _waitingNotice.Hide();
            await Task.Delay(400, waiting.Token);
            _waiting = null;
            return true;
        }
        catch (OperationCanceledException)
        {
            return false;
        }
    }

    /// <returns>True if a delayed capture was waiting.</returns>
    private bool StopWaiting()
    {
        if (_waiting is not { } waiting) return false;
        _waiting = null;
        _waitingNotice.Hide();
        waiting.Cancel();
        return true;
    }

    private async Task CaptureAsync(SnapAction action)
    {
        Rectangle all = ScreenCapture.AllMonitors;
        Rectangle monitor = Native.MonitorAt(Native.CursorPosition).Bounds;
        Rectangle area = action switch
        {
            SnapAction.ActiveWindow => ScreenCapture.BoundsOf(Native.GetForegroundWindow()),
            SnapAction.CurrentMonitor => monitor,
            _ => all,
        };
        if (area.IsEmpty) area = monitor;

        if (_notice.IsVisible || Updates.NoticeIsVisible)
        {
            _notice.Hide();
            Updates.HideNotice();
            // Wait until the screen has really been drawn without the notice.
            Native.DwmFlush();
            Native.DwmFlush();
        }

        using Bitmap screen = ScreenCapture.Grab(area);
        var part = new Rectangle(System.Drawing.Point.Empty, screen.Size);
        if (action is SnapAction.Region or SnapAction.DelayedRegion)
        {
            Rectangle? selected = await RegionOverlay.SelectAsync(screen, area, ScreenCapture.VisibleWindows(), Texts.RegionHelp);
            if (selected is null) return;
            part = selected.Value;
        }
        EncodedImage image = await Task.Run(() => ScreenCapture.Encode(screen, part));

        // Independent of each other: a full disk must not cost the copy on the clipboard, and a
        // blocked clipboard must not cost the file.
        Task? saving = null;
        if (Settings.SaveToFolder)
        {
            string folder = SaveFolder;
            _saving = saving = Task.Run(() => ScreenshotFile.Save(folder, DateTime.Now, image.Png));
        }
        Report(image.Size, copied: await PutAsync(image), saving);
    }

    /// <summary>Runs on its own, so that a slow network folder does not delay the next screenshot.</summary>
    private async void Report(System.Drawing.Size size, bool copied, Task? saving)
    {
        Exception? error = null;
        try
        {
            if (saving is not null) await saving;
        }
        catch (Exception e) when (IsFileError(e))
        {
            error = e;
        }

        bool saved = saving is not null && error is null;
        if (!copied)
            _notice.Show(Texts.NoticeClipboardBusy, saved ? Texts.NoticeFileSaved : error?.Message ?? "", isError: true);
        else if (error is not null)
            _notice.Show(Texts.NoticeFileFailed, error.Message, isError: true, OpenSettings);
        else if (Settings.ShowNotice)
            _notice.Show(string.Format(saved ? Texts.NoticeCopiedAndSaved : Texts.NoticeCopied, size.Width, size.Height),
                string.Format(!saved ? Texts.NoticeDeletedIn
                    : Settings.DeleteFilesAfterDays > 0 ? Texts.NoticeBothDeletedIn : Texts.NoticeClipboardClearedIn,
                    Settings.ClearAfterSeconds, Texts.Days(Settings.DeleteFilesAfterDays)), isError: false);
    }

    private static bool IsFileError(Exception e) =>
        e is IOException or UnauthorizedAccessException or System.Security.SecurityException or ArgumentException or NotSupportedException;

    /// <summary>In the background, because the folder may be on a slow network drive.</summary>
    private void DeleteOldFiles()
    {
        if (!Settings.SaveToFolder || Settings.DeleteFilesAfterDays == 0) return;
        string folder = SaveFolder;
        int days = Settings.DeleteFilesAfterDays;
        Task.Run(() => ScreenshotFile.DeleteExpired(folder, DateTime.UtcNow, days));
    }

    public void OpenSaveFolder()
    {
        try
        {
            Directory.CreateDirectory(SaveFolder);
            Process.Start(new ProcessStartInfo(SaveFolder) { UseShellExecute = true })?.Dispose();
        }
        catch (Exception e) when (IsFileError(e) || e is Win32Exception)
        {
            _notice.Show(SaveFolder, e.Message, isError: true);
        }
    }

    /// <returns>False if another program blocked the clipboard the whole time.</returns>
    private async Task<bool> PutAsync(EncodedImage image)
    {
        var lifetime = TimeSpan.FromSeconds(Settings.ClearAfterSeconds);
        for (int attempt = 0; attempt < 40; attempt++)
        {
            ClipMarker marker = ClipMarker.Create(DateTimeOffset.UtcNow, lifetime);
            if (_clipboard.TryPut(image.Dib, image.Png, marker))
            {
                StartCountdown(lifetime, marker.Left(DateTimeOffset.UtcNow));
                return true;
            }
            await Task.Delay(BusyRetryInterval);
        }
        return false;
    }

    // --- Deletion -----------------------------------------------------------------------------

    /// <summary>Finishes what an earlier run could not, for example because it was killed.</summary>
    private void AdoptLeftover()
    {
        if (!_clipboard.HoldsScreenshot) return;
        ClipMarker? marker = _clipboard.FindMarker();
        if (marker is { } found) StartCountdown(found.Lifetime, found.Left(DateTimeOffset.UtcNow));
        else StartCountdown(TimeSpan.Zero, TimeSpan.Zero);
    }

    private void StartCountdown(TimeSpan total, TimeSpan left)
    {
        _countdown.Start(total, left);
        Tick();
        // Tick() has already finished the job if no time was left.
        if (_countdown.IsRunning) _timer.Start();
    }

    private void Tick()
    {
        if (_countdown.IsDue)
        {
            // While another program has the clipboard open, keep trying until it lets go.
            if (_clipboard.Clear() == ClearResult.Busy) _timer.Interval = BusyRetryInterval;
            else _countdown.Stop();
        }
        else
        {
            // Wake up exactly when the time is over instead of up to one interval later.
            _timer.Interval = TimeSpan.FromMilliseconds(Math.Clamp(_countdown.MillisecondsLeft, 1, TickInterval.TotalMilliseconds));
        }
        if (!_countdown.IsRunning) _timer.Stop();
        UpdateTray();
    }

    private void ClearNow()
    {
        if (!_clipboard.HoldsScreenshot) return;
        StartCountdown(TimeSpan.Zero, TimeSpan.Zero);
    }

    /// <summary>Last chance before the process ends, so this one waits. Safe to call from any thread.</summary>
    public void ClearBeforeExit()
    {
        for (int attempt = 0; attempt < 40 && _clipboard.Clear() == ClearResult.Busy; attempt++)
            Thread.Sleep(BusyRetryInterval);
    }

    private void UpdateTray() => _tray.Update(Texts, Settings.DelaySeconds, Updates.IsBusy ? null : Updates.Offer?.Version,
        _countdown.SecondsLeft, _countdown.Fraction);

    // --- Windows messages ---------------------------------------------------------------------

    private IntPtr OnMessage(IntPtr hwnd, int message, IntPtr wParam, IntPtr lParam, ref bool handled)
    {
        switch (message)
        {
            case Native.WM_HOTKEY when Enum.IsDefined((SnapAction)(int)wParam):
                handled = true;
                Run((SnapAction)(int)wParam);
                break;
            case Native.WM_CLIPBOARDUPDATE:
                handled = true;
                // The user copied something else: nothing left to delete.
                if (_countdown.IsRunning && !_clipboard.HoldsScreenshot)
                {
                    _countdown.Stop();
                    Tick();
                }
                break;
        }
        return IntPtr.Zero;
    }

    private void OnSessionSwitch(object sender, SessionSwitchEventArgs e)
    {
        if (e.Reason != SessionSwitchReason.SessionLock) return;
        _app.Dispatcher.BeginInvoke(DispatcherPriority.Send, () =>
        {
            StopWaiting();
            if (Settings.ClearOnLock) ClearNow();
        });
    }

    public void Dispose()
    {
        SystemEvents.SessionSwitch -= OnSessionSwitch;
        _timer.Stop();
        _hourly.Stop();
        _hotkeys.Release();
        Native.RemoveClipboardFormatListener(_messages.Handle);
        _tray.Dispose();
        Updates.Dispose();
        _messages.Dispose();
        // Let a file that is being written finish.
        try { _saving.Wait(TimeSpan.FromSeconds(5)); }
        catch (AggregateException) { }
    }
}
