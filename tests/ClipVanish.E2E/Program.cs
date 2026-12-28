// End-to-end test: presses real keys, moves the real mouse and checks the real clipboard.
//
//   ClipVanish.E2E.exe <path to ClipVanish.exe> [seconds]
//
// Close ClipVanish first and keep your hands off mouse and keyboard while it runs (about a minute).
// Your ClipVanish settings are put aside and restored at the end. Whatever is on the clipboard is lost.
using System.Diagnostics;
using System.Drawing;
using System.Runtime.InteropServices;
using System.Text.Json;
using System.Windows.Forms;

internal static class Program
{
    private const byte Ctrl = 0x11, Shift = 0x10, Alt = 0x12, Print = 0x2C, Escape = 0x1B, F9 = 0x78;
    private const uint CfDib = 8;
    private static readonly Color WindowColor = Color.FromArgb(200, 30, 120);
    private static readonly uint Marker = RegisterClipboardFormatW("ClipVanish.Marker.v1");
    private static int _failures;

    [STAThread]
    private static int Main(string[] args)
    {
        string exe = Path.GetFullPath(args[0]);
        int lifetime = args.Length > 1 ? int.Parse(args[1]) : 5;
        string settings = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.ApplicationData), "ClipVanish", "settings.json");
        string? saved = File.Exists(settings) ? File.ReadAllText(settings) : null;
        Directory.CreateDirectory(Path.GetDirectoryName(settings)!);
        string folder = Path.Combine(Path.GetTempPath(), "ClipVanish.E2E " + Guid.NewGuid(), "sub");
        void Configure(string saveTo = "") => File.WriteAllText(settings, JsonSerializer.Serialize(
            new
            {
                clearAfterSeconds = lifetime,
                language = "en",
                saveToFolder = saveTo.Length > 0,
                saveFolder = saveTo,
                deleteFilesAfterDays = 1,
                delaySeconds = 3,
                checkForUpdates = false,
                hotkeys = new { delayedRegion = "Ctrl+Alt+F9" },
            }));
        Configure();

        Process app = Start(exe);
        using var window = new Form
        {
            FormBorderStyle = FormBorderStyle.None,
            StartPosition = FormStartPosition.Manual,
            BackColor = WindowColor,
            Bounds = new Rectangle(300, 200, 640, 400),
            Text = "E2E target",
            TopMost = true,
            ShowInTaskbar = false,
        };
        window.Show();
        window.Activate();
        Pump(300);
        try
        {
            Rectangle screen = Screen.FromPoint(Cursor.Position).Bounds;

            Step("Current monitor is copied");
            Press(Ctrl, Shift, Print);
            Check(WaitFor(Holds, 5000), "screenshot arrives");
            var age = Stopwatch.StartNew();
            Check(ImageSize() == screen.Size, $"size {ImageSize()} = {screen.Size}");
            Check(Pixel(400, 300) == WindowColor, $"pixel inside the window: {Pixel(400, 300)}");
            foreach (string format in new[] { "PNG", "ExcludeClipboardContentFromMonitorProcessing", "CanIncludeInClipboardHistory", "CanUploadToCloudClipboard" })
                Check(IsClipboardFormatAvailable(RegisterClipboardFormatW(format)), $"format {format}");

            Step($"It is deleted after {lifetime} s");
            Check(WaitFor(() => !Holds(), lifetime * 1000 + 3000), "deleted");
            double seconds = age.Elapsed.TotalSeconds;
            Check(seconds <= lifetime + 0.3 && seconds > lifetime - 1, $"after {seconds:0.00} s");
            Check(CountClipboardFormats() == 0, "clipboard is empty");
            if (lifetime > 10) return Result();

            Step("The notice of the last screenshot is not in the next one");
            Press(Ctrl, Shift, Print);
            Check(WaitFor(Holds, 5000), "screenshot arrives");
            var corner = new Point(screen.Width - 60, screen.Height - 60 - (screen.Bottom - Screen.FromPoint(Cursor.Position).WorkingArea.Bottom));
            Color without = Pixel(corner.X, corner.Y);
            Pump(700);
            SetText(" ");
            Press(Ctrl, Shift, Print);
            Check(WaitFor(Holds, 5000), "second screenshot arrives");
            // Wine redraws the area behind a hidden window late; Windows composes it at once.
            if (IsWine) Console.WriteLine("  skip under Wine");
            else Check(Pixel(corner.X, corner.Y) == without, $"corner is {without} both times");

            Step("Text copied later is kept");
            SetText("keep me");
            Pump(lifetime * 1000 + 1000);
            Check(Clipboard.GetText() == "keep me", "text is still there");

            Step("Region by dragging, with the frozen picture");
            Press(Ctrl, Print);
            Pump(1000);
            window.BackColor = Color.Lime;
            Drag(new Point(250, 150), new Point(449, 299));
            Check(WaitFor(Holds, 5000), "screenshot arrives");
            Check(ImageSize() == new Size(200, 150), $"size {ImageSize()}");
            Check(Pixel(49, 60) != WindowColor && Pixel(50, 50) == WindowColor && Pixel(199, 149) == WindowColor, "exact edges and old colour");
            window.BackColor = WindowColor;

            Step("A new screenshot restarts the time");
            Pump(3000);
            Press(Ctrl, Shift, Print);
            Check(WaitFor(() => ImageSize() == screen.Size, 5000), "replaced");
            Pump(lifetime * 1000 - 1500);
            Check(Holds(), "still there when the first one would have expired");
            Check(WaitFor(() => !Holds(), 3000), "deleted");

            Step("Region by clicking a window");
            Press(Ctrl, Print);
            Pump(1000);
            Drag(new Point(600, 400), new Point(600, 400));
            Check(WaitFor(Holds, 5000), "screenshot arrives");
            Check(ImageSize() == window.Size, $"size {ImageSize()} = {window.Size}");

            Step("Escape cancels");
            SetText("before");
            Press(Ctrl, Print);
            Pump(1000);
            Press(Escape);
            Pump(1000);
            Check(!Holds() && Clipboard.GetText() == "before", "clipboard untouched");

            Step("Delayed: a menu that was opened in the meantime");
            using (var menu = new ContextMenuStrip { BackColor = Color.Lime, ShowImageMargin = false })
            {
                menu.Items.Add(new ToolStripMenuItem("E2E") { AutoSize = false, Size = new Size(180, 120), BackColor = Color.Lime });
                Press(Ctrl, Alt, F9);
                Pump(1000);
                menu.Show(new Point(700, 300));
                Pump(1500);
                Check(menu.Visible, "menu is still open after 2.5 s");
                Check(HasVisibleWindow(app), "countdown is shown");
                Check(Clipboard.GetText() == "before", "nothing captured yet");
                Size size = menu.Size;
                Pump(1800);
                menu.Close();
                Drag(new Point(760, 380), new Point(760, 380));
                Check(WaitFor(Holds, 5000), "screenshot arrives");
                Check(ImageSize() == size, $"size {ImageSize()} = {size}");
                Check(Pixel(150, 100) == Color.FromArgb(0, 255, 0), $"menu is in the picture: {Pixel(150, 100)}");
            }

            Step("Delayed: the countdown is not in the picture");
            SetText("before");
            Pump(3000);
            Press(Ctrl, Alt, F9);
            Pump(2750);
            Check(!HasVisibleWindow(app), "it has disappeared before the time is up");
            Pump(1200);
            Drag(new Point(screen.X + 10, screen.Y + 10), new Point(screen.Right - 1, screen.Bottom - 1));
            Check(WaitFor(Holds, 5000), "large region arrives");
            if (IsWine) Console.WriteLine("  skip under Wine");
            else Check(Pixel(corner.X - 10, corner.Y - 10) == without, $"corner is {without}");

            Step("Delayed: Escape works although another program is in front");
            SetText("before");
            window.Activate();
            Press(Ctrl, Alt, F9);
            Pump(4000);
            Press(Escape);
            Pump(500);
            Drag(new Point(600, 400), new Point(600, 400));
            Pump(500);
            Check(!Holds() && Clipboard.GetText() == "before", "cancelled");

            Step("Delayed: pressing it again cancels, another capture replaces it");
            Press(Ctrl, Alt, F9);
            Pump(1000);
            Press(Ctrl, Alt, F9);
            Pump(3500);
            Drag(new Point(600, 400), new Point(600, 400));
            Pump(500);
            Check(!Holds() && Clipboard.GetText() == "before", "cancelled");
            Press(Ctrl, Alt, F9);
            Pump(1000);
            Press(Ctrl, Shift, Print);
            Check(WaitFor(Holds, 2000) && ImageSize() == screen.Size, "current monitor at once");
            SetText("before");
            Pump(3500);
            Drag(new Point(600, 400), new Point(600, 400));
            Pump(500);
            Check(!Holds(), "no second screenshot");

            Step("Active window");
            window.Activate();
            Pump(300);
            Press(Ctrl, Alt, Print);
            Check(WaitFor(Holds, 5000), "screenshot arrives");
            Check(ImageSize() == window.Size, $"size {ImageSize()} = {window.Size}");

            Step("Clipboard blocked by another program when the time is up");
            Pump(lifetime * 1000 - 1500);
            Check(OpenClipboard(window.Handle), "blocked by the test");
            Thread.Sleep(3000);
            bool stillThere = IsClipboardFormatAvailable(Marker);
            CloseClipboard();
            Check(stillThere, "could not be deleted while blocked");
            Check(WaitFor(() => !Holds(), 500), "deleted right after");

            Step("Windows is shut down");
            Press(Ctrl, Shift, Print);
            Check(WaitFor(Holds, 5000), "screenshot arrives");
            EndSession(app);
            Check(app.WaitForExit(5000), "ClipVanish has ended");
            Check(!Holds(), "deleted");
            // A folder inside of a file cannot exist.
            Configure(saveTo: Path.Combine(settings, "impossible"));
            app = Start(exe);

            Step("Killed and restarted, while the folder for files is not available");
            Press(Ctrl, Shift, Print);
            Check(WaitFor(Holds, 5000), "screenshot arrives");
            age.Restart();
            app.Kill();
            app.WaitForExit();
            Check(Holds(), "left behind by the killed process");
            Configure(saveTo: folder);
            app = Start(exe);
            Check(WaitFor(() => !Holds(), lifetime * 1000 + 3000), $"deleted after {age.Elapsed.TotalSeconds:0.00} s");

            Step("Saved as files as well");
            Check(!Directory.Exists(folder), "folder does not exist yet");
            string[] Files() => Directory.Exists(folder) ? Directory.GetFiles(folder) : [];
            Press(Ctrl, Shift, Print);
            Check(WaitFor(() => Files().Length == 1, 5000), "first file");
            Pump(200);
            Press(Ctrl, Shift, Print);
            Check(WaitFor(() => Files().Length == 2, 5000), "second file");
            Pump(500);
            foreach (string file in Files())
            {
                using var image = new Bitmap(file);
                Check(image.Size == screen.Size && image.GetPixel(400, 300) == WindowColor, Path.GetFileName(file));
            }
            Check(WaitFor(() => !Holds(), lifetime * 1000 + 3000), "deleted from the clipboard");
            Check(Files().Length == 2, "files are still there");

            Step("Old files are deleted");
            string[] own = Files();
            string foreign = Path.Combine(folder, "Screenshot 2020-01-02 03-04-05.png");
            using (var image = new Bitmap(10, 10)) image.Save(foreign, System.Drawing.Imaging.ImageFormat.Png);
            File.SetLastWriteTimeUtc(foreign, DateTime.UtcNow.AddDays(-2));
            File.SetLastWriteTimeUtc(own[0], DateTime.UtcNow.AddDays(-2));
            File.SetLastWriteTimeUtc(own[1], DateTime.UtcNow.AddHours(-23));
            app.Kill();
            app.WaitForExit();
            app = Start(exe);
            Check(WaitFor(() => !File.Exists(own[0]), 5000), "older than a day: deleted");
            Pump(500);
            Check(File.Exists(own[1]), "23 hours old: kept");
            Check(File.Exists(foreign), "saved by another program: kept");

            Step("Second start opens the settings of the first");
            using (Process second = Process.Start(exe)) Check(second.WaitForExit(15000), "second instance ends");
            Check(WaitFor(() => FindWindowW(null, "ClipVanish – Settings") != IntPtr.Zero, 5000), "settings are open");
            return Result();
        }
        finally
        {
            if (!app.HasExited) app.Kill();
            app.WaitForExit();
            if (Directory.Exists(folder)) Directory.Delete(Path.GetDirectoryName(folder)!, recursive: true);
            if (saved is null) File.Delete(settings);
            else File.WriteAllText(settings, saved);
        }
    }

    private static bool IsWine =>
        NativeLibrary.TryGetExport(NativeLibrary.Load("ntdll.dll"), "wine_get_version", out _);

    private static int Result()
    {
        Console.WriteLine(_failures == 0 ? "\nALL PASSED" : $"\n{_failures} FAILED");
        return _failures == 0 ? 0 : 1;
    }

    private static void Step(string name) => Console.WriteLine($"\n{name}");

    private static void Check(bool ok, string what)
    {
        if (!ok) _failures++;
        Console.WriteLine($"  {(ok ? "ok  " : "FAIL")} {what}");
    }

    private static Process Start(string exe)
    {
        Process process = Process.Start(exe, "--background");
        // Ready as soon as the shortcut is taken.
        bool Taken()
        {
            if (!RegisterHotKey(IntPtr.Zero, 1, 2, Print)) return true;
            UnregisterHotKey(IntPtr.Zero, 1);
            return false;
        }
        if (!WaitFor(Taken, 30000)) throw new TimeoutException("ClipVanish did not start.");
        Pump(500);
        return process;
    }

    private static bool Holds() => IsClipboardFormatAvailable(Marker);

    private static void Pump(int milliseconds) => WaitFor(() => false, milliseconds);

    private static bool WaitFor(Func<bool> condition, int milliseconds)
    {
        var watch = Stopwatch.StartNew();
        while (watch.ElapsedMilliseconds < milliseconds)
        {
            if (condition()) return true;
            Application.DoEvents();
            Thread.Sleep(10);
        }
        return condition();
    }

    private static void SetText(string text) => Clipboard.SetDataObject(text, copy: true, retryTimes: 20, retryDelay: 50);

    private static void Press(params byte[] keys)
    {
        foreach (byte key in keys) keybd_event(key, 0, 0, 0);
        foreach (byte key in keys.Reverse()) keybd_event(key, 0, 2, 0);
        Pump(50);
    }

    private static void Drag(Point from, Point to)
    {
        MoveTo(from);
        mouse_event(2, 0, 0, 0, 0);
        Pump(100);
        if (from != to)
        {
            MoveTo(new Point((from.X + to.X) / 2, (from.Y + to.Y) / 2));
            MoveTo(to);
        }
        mouse_event(4, 0, 0, 0, 0);
    }

    private static void MoveTo(Point target)
    {
        const uint move = 1, virtualDesktop = 0x4000, absolute = 0x8000;
        Rectangle all = SystemInformation.VirtualScreen;
        int x = (int)(((target.X - all.X) * 65536L + 32768) / all.Width);
        int y = (int)(((target.Y - all.Y) * 65536L + 32768) / all.Height);
        // Twice, because Wine follows each step with an event for the position before it.
        for (int i = 0; i < 2; i++)
        {
            // Windows rounds down when converting back, so aim at the middle of the pixel.
            mouse_event(move | virtualDesktop | absolute, x, y, 0, 0);
            Pump(100);
        }
    }

    private static List<IntPtr> WindowsOf(Process process)
    {
        var windows = new List<IntPtr>();
        EnumWindows((window, _) =>
        {
            GetWindowThreadProcessId(window, out int owner);
            if (owner == process.Id) windows.Add(window);
            return true;
        }, 0);
        return windows;
    }

    private static bool HasVisibleWindow(Process process) => WindowsOf(process).Any(IsWindowVisible);

    /// <summary>Sends what Windows sends to every program when the user logs off.</summary>
    private static void EndSession(Process process)
    {
        const uint queryEndSession = 0x11, endSession = 0x16, abortIfHung = 2;
        List<IntPtr> windows = WindowsOf(process);
        foreach (IntPtr window in windows) SendMessageTimeoutW(window, queryEndSession, 0, 0, abortIfHung, 3000, out _);
        foreach (IntPtr window in windows) SendMessageTimeoutW(window, endSession, 1, 0, abortIfHung, 3000, out _);
    }

    private static byte[] ReadDib()
    {
        for (int i = 0; i < 40; i++)
        {
            if (OpenClipboard(IntPtr.Zero))
            {
                try
                {
                    IntPtr handle = GetClipboardData(CfDib);
                    if (handle == IntPtr.Zero) return [];
                    var data = new byte[(int)GlobalSize(handle)];
                    Marshal.Copy(GlobalLock(handle), data, 0, data.Length);
                    GlobalUnlock(handle);
                    return data;
                }
                finally { CloseClipboard(); }
            }
            Pump(25);
        }
        return [];
    }

    private static Size ImageSize()
    {
        byte[] dib = ReadDib();
        return dib.Length < 40 ? Size.Empty : new Size(BitConverter.ToInt32(dib, 4), BitConverter.ToInt32(dib, 8));
    }

    private static Color Pixel(int x, int y)
    {
        byte[] dib = ReadDib();
        if (dib.Length < 40) return Color.Empty;
        int width = BitConverter.ToInt32(dib, 4), height = BitConverter.ToInt32(dib, 8), stride = (width * 3 + 3) & ~3;
        int at = 40 + (height - 1 - y) * stride + x * 3;
        return Color.FromArgb(dib[at + 2], dib[at + 1], dib[at]);
    }

    [DllImport("user32.dll", CharSet = CharSet.Unicode)] private static extern uint RegisterClipboardFormatW(string name);
    [DllImport("user32.dll")] private static extern bool IsClipboardFormatAvailable(uint format);
    [DllImport("user32.dll")] private static extern int CountClipboardFormats();
    [DllImport("user32.dll")] private static extern bool OpenClipboard(IntPtr hwnd);
    [DllImport("user32.dll")] private static extern bool CloseClipboard();
    [DllImport("user32.dll")] private static extern IntPtr GetClipboardData(uint format);
    [DllImport("kernel32.dll")] private static extern IntPtr GlobalLock(IntPtr handle);
    [DllImport("kernel32.dll")] private static extern bool GlobalUnlock(IntPtr handle);
    [DllImport("kernel32.dll")] private static extern nuint GlobalSize(IntPtr handle);
    [DllImport("user32.dll")] private static extern bool RegisterHotKey(IntPtr hwnd, int id, uint modifiers, uint vk);
    [DllImport("user32.dll")] private static extern bool UnregisterHotKey(IntPtr hwnd, int id);
    [DllImport("user32.dll")] private static extern void keybd_event(byte key, byte scan, uint flags, nuint extra);
    [DllImport("user32.dll")] private static extern void mouse_event(uint flags, int x, int y, uint data, nuint extra);
    private delegate bool EnumWindowsProc(IntPtr window, nint parameter);
    [DllImport("user32.dll")] private static extern bool EnumWindows(EnumWindowsProc callback, nint parameter);
    [DllImport("user32.dll")] private static extern bool IsWindowVisible(IntPtr window);
    [DllImport("user32.dll")] private static extern uint GetWindowThreadProcessId(IntPtr window, out int process);
    [DllImport("user32.dll")] private static extern nint SendMessageTimeoutW(IntPtr window, uint message, nint wParam, nint lParam, uint flags, uint timeout, out nint result);
    [DllImport("user32.dll", CharSet = CharSet.Unicode)] private static extern IntPtr FindWindowW(string? className, string title);
}
