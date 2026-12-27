using System.Drawing;
using System.Drawing.Drawing2D;
using ClipVanish.Core;
using ClipVanish.Platform;
using WinForms = System.Windows.Forms;

namespace ClipVanish.Capture;

/// <summary>
/// Shows the frozen screen and lets the user drag a region or click a window. One window covers all
/// monitors and works in physical pixels, so mixed scaling factors need no conversion.
/// </summary>
internal sealed class RegionOverlay : WinForms.Form
{
    private static readonly Color Accent = Color.FromArgb(76, 194, 255);

    private readonly Bitmap _screen;
    private readonly Point _origin;
    private readonly List<Rectangle> _windows;
    private readonly string _help;
    private readonly TaskCompletionSource<Rectangle?> _result = new();
    private readonly SolidBrush _dim = new(Color.FromArgb(120, 0, 0, 0));
    private Point? _start;
    private bool _dragging;
    private bool _helpVisible = true;
    private Rectangle _selection;
    private Rectangle _painted;

    /// <param name="screen">Screenshot of all monitors. The overlay does not dispose it.</param>
    /// <param name="area">Position of that screenshot on the desktop.</param>
    /// <param name="windows">Window bounds in desktop coordinates, topmost first.</param>
    private RegionOverlay(Bitmap screen, Rectangle area, IEnumerable<Rectangle> windows, string help)
    {
        _screen = screen;
        _origin = area.Location;
        _windows = windows.Select(ToLocal).ToList();
        _help = help;

        AutoScaleMode = WinForms.AutoScaleMode.None;
        FormBorderStyle = WinForms.FormBorderStyle.None;
        StartPosition = WinForms.FormStartPosition.Manual;
        ShowInTaskbar = false;
        TopMost = true;
        DoubleBuffered = true;
        Cursor = WinForms.Cursors.Cross;
        Text = "ClipVanish";
        Bounds = area;
    }

    /// <returns>The selected part of the screenshot, or null if the user cancelled.</returns>
    public static async Task<Rectangle?> SelectAsync(Bitmap screen, Rectangle area, IEnumerable<Rectangle> windows, string help)
    {
        using var overlay = new RegionOverlay(screen, area, windows, help);
        overlay.Show();
        // Windows may have moved or scaled the window for one of the monitors it covers.
        Native.SetWindowPos(overlay.Handle, Native.HWND_TOPMOST, area.X, area.Y, area.Width, area.Height, 0);
        // Windows only lets the program with the latest input come to the front. After a delayed
        // capture that is not this one, and Esc would not arrive. An empty mouse movement counts.
        Native.mouse_event(Native.MOUSEEVENTF_MOVE, 0, 0, 0, 0);
        overlay.Activate();
        Native.SetForegroundWindow(overlay.Handle);
        overlay.HighlightWindowAt(overlay.ToLocal(Native.CursorPosition));
        return await overlay._result.Task;
    }

    private Point ToLocal(Point p) => new(p.X - _origin.X, p.Y - _origin.Y);
    private Rectangle ToLocal(Rectangle r) => new(ToLocal(r.Location), r.Size);
    private Rectangle LocalMonitorAt(Point local) =>
        ToLocal(Native.MonitorAt(new Point(local.X + _origin.X, local.Y + _origin.Y)).Bounds);

    private void Finish(Rectangle? selection)
    {
        if (!_result.TrySetResult(selection is { Width: > 0, Height: > 0 } ? selection : null)) return;
        Hide();
    }

    private void HighlightWindowAt(Point local)
    {
        Rectangle target = Geometry.Pick(_windows, LocalMonitorAt(local), local);
        Select(Rectangle.Intersect(target, new Rectangle(Point.Empty, _screen.Size)));
    }

    private void Select(Rectangle selection)
    {
        if (selection == _selection) return;
        _selection = selection;
        Rectangle now = PaintedArea();
        Invalidate(_painted);
        Invalidate(now);
        _painted = now;
    }

    /// <summary>Selection plus its frame and size label.</summary>
    private Rectangle PaintedArea()
    {
        Rectangle area = Rectangle.Inflate(_selection, 4, 4);
        return Rectangle.Union(area, Rectangle.Inflate(LabelBounds(null, out _, out _), 2, 2));
    }

    protected override void OnMouseDown(WinForms.MouseEventArgs e)
    {
        if (e.Button == WinForms.MouseButtons.Left) _start = e.Location;
        else Finish(null);
    }

    protected override void OnMouseMove(WinForms.MouseEventArgs e)
    {
        if (_start is not { } start)
        {
            HighlightWindowAt(e.Location);
            return;
        }
        if (!_dragging && Geometry.IsDrag(start, e.Location, 4))
        {
            _dragging = true;
            _helpVisible = false;
            Invalidate();
        }
        if (_dragging) Select(Geometry.Between(start, e.Location, new Rectangle(Point.Empty, _screen.Size)));
    }

    protected override void OnMouseUp(WinForms.MouseEventArgs e)
    {
        if (e.Button != WinForms.MouseButtons.Left || _start is null) return;
        // After a quick movement the last position may arrive with the button only.
        OnMouseMove(e);
        Finish(_selection);
    }

    protected override void OnKeyDown(WinForms.KeyEventArgs e)
    {
        if (e.KeyCode == WinForms.Keys.Escape) Finish(null);
    }

    protected override void OnFormClosed(WinForms.FormClosedEventArgs e)
    {
        base.OnFormClosed(e);
        Finish(null);
    }

    protected override void WndProc(ref WinForms.Message m)
    {
        // The overlay always works in physical pixels, whatever monitor Windows assigns it to.
        if (m.Msg == Native.WM_DPICHANGED) return;
        base.WndProc(ref m);
    }

    protected override void OnPaintBackground(WinForms.PaintEventArgs e) { }

    protected override void OnPaint(WinForms.PaintEventArgs e)
    {
        Graphics g = e.Graphics;
        g.InterpolationMode = InterpolationMode.NearestNeighbor;
        g.CompositingMode = CompositingMode.SourceCopy;
        g.DrawImage(_screen, e.ClipRectangle, e.ClipRectangle, GraphicsUnit.Pixel);
        g.CompositingMode = CompositingMode.SourceOver;

        foreach (Rectangle part in Geometry.Around(_selection, e.ClipRectangle))
            g.FillRectangle(_dim, part);
        using (var pen = new Pen(Accent, 2) { Alignment = PenAlignment.Center })
            g.DrawRectangle(pen, Rectangle.Inflate(_selection, 1, 1));

        g.SmoothingMode = SmoothingMode.AntiAlias;
        g.TextRenderingHint = System.Drawing.Text.TextRenderingHint.AntiAlias;
        if (!_selection.IsEmpty)
        {
            Rectangle label = LabelBounds(g, out string text, out Font font);
            using (font) DrawPill(g, label, text, font);
        }
        if (_helpVisible) DrawHelp(g);
    }

    private static Font CreateFont(double scale) =>
        new("Segoe UI", (float)(13 * scale), FontStyle.Regular, GraphicsUnit.Pixel);

    private Rectangle LabelBounds(Graphics? g, out string text, out Font font)
    {
        Point corner = _selection.Location;
        double scale = Native.MonitorAt(new Point(corner.X + _origin.X, corner.Y + _origin.Y)).Scale;
        text = $"{_selection.Width} × {_selection.Height}";
        font = CreateFont(scale);
        // Fixed width, so that the area to repaint is known before drawing.
        var size = new Size((int)(104 * scale), (int)(26 * scale));
        int gap = (int)(8 * scale);
        Rectangle monitor = LocalMonitorAt(corner);
        int y = corner.Y - size.Height - gap;
        if (y < monitor.Top) y = corner.Y + gap;
        int x = Math.Clamp(corner.X, monitor.Left, Math.Max(monitor.Left, monitor.Right - size.Width));
        if (g is null) font.Dispose();
        return new Rectangle(x, y, size.Width, size.Height);
    }

    private void DrawHelp(Graphics g)
    {
        foreach (WinForms.Screen screen in WinForms.Screen.AllScreens)
        {
            Rectangle monitor = ToLocal(screen.Bounds);
            using Font font = CreateFont(Native.MonitorAt(screen.Bounds.Location).Scale * 1.1);
            SizeF text = g.MeasureString(_help, font);
            var pill = new Rectangle(0, 0, (int)(text.Width + font.Size * 2.4f), (int)(text.Height * 2));
            pill.X = monitor.X + (monitor.Width - pill.Width) / 2;
            pill.Y = monitor.Y + monitor.Height / 12;
            DrawPill(g, pill, _help, font);
        }
    }

    private static void DrawPill(Graphics g, Rectangle bounds, string text, Font font)
    {
        int d = Math.Min(bounds.Height, (int)font.Size);
        using var path = new GraphicsPath();
        path.AddArc(bounds.X, bounds.Y, d, d, 180, 90);
        path.AddArc(bounds.Right - d, bounds.Y, d, d, 270, 90);
        path.AddArc(bounds.Right - d, bounds.Bottom - d, d, d, 0, 90);
        path.AddArc(bounds.X, bounds.Bottom - d, d, d, 90, 90);
        path.CloseFigure();
        using var back = new SolidBrush(Color.FromArgb(235, 32, 32, 32));
        g.FillPath(back, path);
        using var format = new StringFormat { Alignment = StringAlignment.Center, LineAlignment = StringAlignment.Center, FormatFlags = StringFormatFlags.NoWrap };
        g.DrawString(text, font, Brushes.White, bounds, format);
    }

    protected override void Dispose(bool disposing)
    {
        if (disposing) _dim.Dispose();
        base.Dispose(disposing);
    }
}
