using System.Diagnostics;
using System.IO;
using ClipVanish.Core;

namespace ClipVanish.Platform;

/// <summary>
/// Finds out who is using a shortcut. Windows only says "taken" and offers no way to ask by whom.
/// Shortcut files can be read exactly. For programs the combination is triggered once to see who
/// reacts; this needs neither administrator rights nor code in other processes.
/// </summary>
internal static class HotkeyOwner
{
    private static readonly TimeSpan BaselineTime = TimeSpan.FromMilliseconds(400);
    private static readonly TimeSpan ReactionTime = TimeSpan.FromSeconds(2.5);

    // Parts of Windows that show windows on many occasions. Reported only if nobody else reacts.
    private static readonly HashSet<string> SystemProcesses = new(StringComparer.OrdinalIgnoreCase)
    {
        "explorer", "ctfmon", "dwm", "TextInputHost", "ShellExperienceHost", "StartMenuExperienceHost", "SearchHost",
        "conhost", "svchost", "dllhost", "RuntimeBroker", "backgroundTaskHost", "taskhostw",
    };

    // Programs that are known to register global shortcuts.
    private static readonly HashSet<string> UsualSuspects = new(StringComparer.OrdinalIgnoreCase)
    {
        "ShareX", "Greenshot", "Lightshot", "PicPick", "Snagit32", "SnagitCapture", "SnagitEditor", "SnippingTool",
        "ScreenClippingHost", "flameshot", "Monosnap", "Screenpresso", "GyazoWin", "Discord", "ms-teams", "Slack", "Zoom",
        "NVIDIA Overlay", "NVIDIA Share", "RadeonSoftware", "AMDRSServ", "steam", "obs64", "PowerToys", "AutoHotkey",
        "AutoHotkey64", "AutoHotkey32", "AutoHotkeyU64", "lghub", "KeePass", "KeePassXC", "1Password", "Ditto", "OneDrive",
        "Dropbox", "Spotify", "TeamViewer", "AnyDesk",
    };

    /// <summary>Looks for a desktop or start menu shortcut with this combination.</summary>
    /// <returns>Path of the .lnk file, or null.</returns>
    public static string? FindShellLink(Hotkey hotkey)
    {
        var options = new EnumerationOptions { RecurseSubdirectories = true, IgnoreInaccessible = true };
        var header = new byte[ShellLink.HeaderSize];
        foreach (Environment.SpecialFolder place in new[]
        {
            Environment.SpecialFolder.DesktopDirectory, Environment.SpecialFolder.CommonDesktopDirectory,
            Environment.SpecialFolder.StartMenu, Environment.SpecialFolder.CommonStartMenu,
        })
        {
            string folder = Environment.GetFolderPath(place);
            if (!Directory.Exists(folder)) continue;
            foreach (string file in Directory.EnumerateFiles(folder, "*.lnk", options))
            {
                try
                {
                    using FileStream stream = File.OpenRead(file);
                    int length = stream.ReadAtLeast(header, header.Length, throwOnEndOfStream: false);
                    if (ShellLink.ReadHotkey(header.AsSpan(0, length)) == hotkey) return file;
                }
                catch (Exception e) when (e is IOException or UnauthorizedAccessException) { }
            }
        }
        return null;
    }

    /// <summary>Triggers the combination once and watches which programs show, hide or activate a window, copy something or start.</summary>
    /// <returns>Names in the order of their reaction. Empty if nobody visibly reacted.</returns>
    public static async Task<IReadOnlyList<string>> ObserveAsync(Hotkey hotkey)
    {
        var restless = new HashSet<int>();
        var reactions = new Dictionary<int, (string Name, bool IsSystem)>();
        var order = new List<int>();
        bool triggered = false;

        void Note(int process)
        {
            if (process == 0 || process == Environment.ProcessId) return;
            // Whoever is busy before the key press proves nothing by being busy afterwards.
            if (!triggered) restless.Add(process);
            else if (!restless.Contains(process) && !reactions.ContainsKey(process) && Describe(process) is { } reaction)
            {
                reactions.Add(process, reaction);
                order.Add(process);
            }
        }

        void OnEvent(IntPtr hook, uint kind, IntPtr window, int item, int child, uint thread, uint time)
        {
            if (item != 0 || child != 0 || Native.GetAncestor(window, Native.GA_ROOT) != window) return;
            if (kind != Native.EVENT_SYSTEM_FOREGROUND
                && (!Native.GetWindowRect(window, out Native.RECT rect) || rect.ToRectangle() is not { Width: > 1, Height: > 1 })) return;
            Native.GetWindowThreadProcessId(window, out int process);
            Note(process);
        }

        Native.WinEventProc callback = OnEvent;
        IntPtr foreground = Listen(Native.EVENT_SYSTEM_FOREGROUND, Native.EVENT_SYSTEM_FOREGROUND, callback);
        IntPtr windows = Listen(Native.EVENT_OBJECT_SHOW, Native.EVENT_OBJECT_HIDE, callback);
        try
        {
            HashSet<int> running = RunningProcesses();
            await Task.Delay(BaselineTime);
            uint clipboard = Native.GetClipboardSequenceNumber();
            triggered = true;
            Press(hotkey);

            var watch = Stopwatch.StartNew();
            while (watch.Elapsed < ReactionTime)
            {
                await Task.Delay(100);
                if (clipboard != Native.GetClipboardSequenceNumber())
                {
                    clipboard = Native.GetClipboardSequenceNumber();
                    Native.GetWindowThreadProcessId(Native.GetClipboardOwner(), out int process);
                    Note(process);
                }
                // A clear answer: only wait for stragglers.
                if (reactions.Values.Any(r => !r.IsSystem) && watch.Elapsed < ReactionTime - TimeSpan.FromMilliseconds(500))
                {
                    await Task.Delay(400);
                    break;
                }
            }
            if (reactions.Count == 0)
                foreach (int process in RunningProcesses().Except(running)) Note(process);
        }
        finally
        {
            Native.UnhookWinEvent(foreground);
            Native.UnhookWinEvent(windows);
            GC.KeepAlive(callback);
        }

        IEnumerable<(string Name, bool IsSystem)> found = order.Select(process => reactions[process]);
        if (found.Any(r => !r.IsSystem)) found = found.Where(r => !r.IsSystem);
        return found.Select(r => r.Name).Distinct().ToList();
    }

    /// <summary>Running programs that often use global shortcuts. A hint, not a finding.</summary>
    public static IReadOnlyList<string> RunningSuspects()
    {
        var names = new SortedSet<string>(StringComparer.CurrentCultureIgnoreCase);
        foreach (Process process in Process.GetProcesses())
            using (process)
                if (UsualSuspects.Contains(process.ProcessName)) names.Add(process.ProcessName);
        return [.. names];
    }

    private static IntPtr Listen(uint first, uint last, Native.WinEventProc callback) =>
        Native.SetWinEventHook(first, last, IntPtr.Zero, callback, 0, 0, Native.WINEVENT_OUTOFCONTEXT | Native.WINEVENT_SKIPOWNPROCESS);

    private static HashSet<int> RunningProcesses()
    {
        var ids = new HashSet<int>();
        foreach (Process process in Process.GetProcesses())
            using (process) ids.Add(process.Id);
        return ids;
    }

    private static (string Name, bool IsSystem)? Describe(int id)
    {
        try
        {
            using Process process = Process.GetProcessById(id);
            string name = process.ProcessName;
            string? description = null;
            if (Native.ImagePath(id) is { } path) description = FileVersionInfo.GetVersionInfo(path).FileDescription?.Trim();
            string shown = string.IsNullOrEmpty(description) || description.Equals(name, StringComparison.OrdinalIgnoreCase)
                ? name : $"{description} ({name}.exe)";
            return (shown, SystemProcesses.Contains(name));
        }
        catch (Exception e) when (e is ArgumentException or InvalidOperationException or IOException or System.ComponentModel.Win32Exception)
        {
            // Already gone.
            return null;
        }
    }

    private static void Press(Hotkey hotkey)
    {
        var keys = new List<int>();
        if (hotkey.Modifiers.HasFlag(HotkeyModifiers.Win)) keys.Add(0x5B);
        if (hotkey.Modifiers.HasFlag(HotkeyModifiers.Control)) keys.Add(0x11);
        if (hotkey.Modifiers.HasFlag(HotkeyModifiers.Alt)) keys.Add(0x12);
        if (hotkey.Modifiers.HasFlag(HotkeyModifiers.Shift)) keys.Add(0x10);
        keys.Add(hotkey.VirtualKey);

        const uint extended = 1, keyUp = 2;
        uint Flags(int key) => key is (>= 0x21 and <= 0x28) or 0x2C or 0x2D or 0x2E or 0x5B or 0x6F ? extended : 0;
        byte Scan(int key) => (byte)Native.MapVirtualKeyExW((uint)key, 0, Native.GetKeyboardLayout(0));
        foreach (int key in keys) Native.keybd_event((byte)key, Scan(key), Flags(key), 0);
        foreach (int key in Enumerable.Reverse(keys)) Native.keybd_event((byte)key, Scan(key), Flags(key) | keyUp, 0);
    }
}
