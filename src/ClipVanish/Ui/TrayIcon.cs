using System.Drawing;
using System.Drawing.Drawing2D;
using ClipVanish.Core;
using ClipVanish.Platform;
using WinForms = System.Windows.Forms;

namespace ClipVanish.Ui;

/// <summary>Icon in the notification area. While a screenshot is on the clipboard it shows the time left as a ring.</summary>
internal sealed class TrayIcon : IDisposable
{
    private const int RingSteps = 30;

    private readonly WinForms.NotifyIcon _icon = new();
    private readonly WinForms.ToolStripMenuItem _region, _delayed, _all, _clear, _update, _settings, _exit;
    private readonly Icon _idle;
    private Icon? _ring;
    private int _shownStep = -1;

    public TrayIcon(Action openSettings, Action<SnapAction> run, Action update, Action exit)
    {
        _region = new WinForms.ToolStripMenuItem("", null, (_, _) => run(SnapAction.Region));
        _delayed = new WinForms.ToolStripMenuItem("", null, (_, _) => run(SnapAction.DelayedRegion));
        _all = new WinForms.ToolStripMenuItem("", null, (_, _) => run(SnapAction.AllMonitors));
        _clear = new WinForms.ToolStripMenuItem("", null, (_, _) => run(SnapAction.ClearNow));
        _update = new WinForms.ToolStripMenuItem("", null, (_, _) => update());
        _settings = new WinForms.ToolStripMenuItem("", null, (_, _) => openSettings());
        _exit = new WinForms.ToolStripMenuItem("", null, (_, _) => exit());
        var menu = new WinForms.ContextMenuStrip();
        menu.Items.AddRange([_region, _delayed, _all, new WinForms.ToolStripSeparator(), _clear, new WinForms.ToolStripSeparator(), _update, _settings, _exit]);

        _idle = LoadIcon(WinForms.SystemInformation.SmallIconSize);
        _icon.ContextMenuStrip = menu;
        _icon.MouseClick += (_, e) =>
        {
            if (e.Button == WinForms.MouseButtons.Left) openSettings();
        };
    }

    private static Icon LoadIcon(System.Drawing.Size size)
    {
        using System.IO.Stream stream = typeof(TrayIcon).Assembly.GetManifestResourceStream("ClipVanish.ico")!;
        return new Icon(stream, size);
    }

    /// <param name="newVersion">A version to offer, or null.</param>
    public void Update(Texts texts, int delaySeconds, Version? newVersion, int secondsLeft, double fraction)
    {
        bool active = secondsLeft > 0;
        _region.Text = texts.MenuCaptureRegion;
        _delayed.Text = string.Format(texts.MenuCaptureDelayed, delaySeconds);
        _all.Text = texts.MenuCaptureAll;
        _clear.Text = texts.MenuClearNow;
        _clear.Enabled = active;
        _update.Text = string.Format(texts.MenuUpdate, newVersion);
        _update.Visible = newVersion is not null;
        _settings.Text = texts.MenuSettings;
        _exit.Text = texts.MenuExit;

        string tip = active ? string.Format(texts.TrayActive, secondsLeft) : texts.TrayIdle;
        if (_icon.Text != tip) _icon.Text = tip;

        int step = active ? (int)Math.Ceiling(fraction * RingSteps) : 0;
        if (step == _shownStep) return;
        _shownStep = step;
        Icon? previous = _ring;
        _ring = active ? DrawRing((float)step / RingSteps) : null;
        _icon.Icon = _ring ?? _idle;
        _icon.Visible = true;
        Destroy(previous);
    }

    private static Icon DrawRing(float fraction)
    {
        int size = WinForms.SystemInformation.SmallIconSize.Width;
        using var bitmap = new Bitmap(size, size);
        using (Graphics g = Graphics.FromImage(bitmap))
        {
            g.SmoothingMode = SmoothingMode.AntiAlias;
            float width = size / 5f;
            var ring = new RectangleF(width / 2, width / 2, size - width - 0.5f, size - width - 0.5f);
            using var track = new Pen(Color.FromArgb(90, 128, 128, 128), width);
            using var left = new Pen(Color.FromArgb(0, 145, 234), width);
            using var dot = new SolidBrush(left.Color);
            g.DrawEllipse(track, ring);
            g.DrawArc(left, ring, -90, 360 * fraction);
            g.FillEllipse(dot, RectangleF.Inflate(ring, -size / 4f, -size / 4f));
        }
        return Icon.FromHandle(bitmap.GetHicon());
    }

    /// <summary>Icon.FromHandle does not own its handle, so it has to be released by hand.</summary>
    private static void Destroy(Icon? icon)
    {
        if (icon is null) return;
        Native.DestroyIcon(icon.Handle);
        icon.Dispose();
    }

    public void Dispose()
    {
        _icon.Visible = false;
        _icon.ContextMenuStrip?.Dispose();
        _icon.Dispose();
        Destroy(_ring);
        _idle.Dispose();
    }
}
