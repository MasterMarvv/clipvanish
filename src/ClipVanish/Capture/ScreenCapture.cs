using System.Drawing;
using System.Drawing.Imaging;
using System.IO;
using System.Runtime.InteropServices;
using ClipVanish.Core;
using ClipVanish.Platform;
using WinForms = System.Windows.Forms;

namespace ClipVanish.Capture;

internal sealed record EncodedImage(byte[] Dib, byte[] Png, Size Size);

internal static class ScreenCapture
{
    /// <summary>All screens together, in physical pixels. The origin can be negative.</summary>
    public static Rectangle AllMonitors => WinForms.SystemInformation.VirtualScreen;

    /// <exception cref="System.ComponentModel.Win32Exception">The desktop is not accessible, for example while a UAC prompt is open.</exception>
    public static Bitmap Grab(Rectangle area)
    {
        var bitmap = new Bitmap(area.Width, area.Height, PixelFormat.Format32bppRgb);
        try
        {
            using Graphics graphics = Graphics.FromImage(bitmap);
            graphics.CopyFromScreen(area.Location, Point.Empty, area.Size, CopyPixelOperation.SourceCopy);
            return bitmap;
        }
        catch
        {
            bitmap.Dispose();
            throw;
        }
    }

    /// <summary>Two formats: CF_DIB is understood everywhere, PNG is preferred by browsers and Office.</summary>
    public static EncodedImage Encode(Bitmap source, Rectangle part)
    {
        using Bitmap image = source.Clone(part, PixelFormat.Format24bppRgb);
        image.SetResolution(96, 96);

        using var png = new MemoryStream();
        image.Save(png, ImageFormat.Png);

        BitmapData data = image.LockBits(new Rectangle(Point.Empty, image.Size), ImageLockMode.ReadOnly, PixelFormat.Format24bppRgb);
        try
        {
            unsafe
            {
                // The last row may be shorter than the stride.
                int length = data.Stride * (data.Height - 1) + data.Width * 3;
                var pixels = new ReadOnlySpan<byte>((void*)data.Scan0, length);
                return new EncodedImage(DibEncoder.FromBgr24(pixels, image.Width, image.Height, data.Stride), png.ToArray(), image.Size);
            }
        }
        finally
        {
            image.UnlockBits(data);
        }
    }

    /// <summary>The visible frame without the invisible resize border that GetWindowRect includes.</summary>
    public static Rectangle BoundsOf(IntPtr window)
    {
        int size = Marshal.SizeOf<Native.RECT>();
        if (Native.DwmGetWindowAttribute(window, Native.DWMWA_EXTENDED_FRAME_BOUNDS, out Native.RECT rect, size) != 0
            && !Native.GetWindowRect(window, out rect))
            return Rectangle.Empty;
        return Rectangle.Intersect(rect.ToRectangle(), AllMonitors);
    }

    /// <summary>Visible top-level windows, topmost first.</summary>
    public static List<Rectangle> VisibleWindows()
    {
        var result = new List<Rectangle>();
        Native.EnumWindows((window, _) =>
        {
            if (!Native.IsWindowVisible(window) || Native.IsIconic(window)) return true;
            if ((Native.GetWindowLongPtr(window, Native.GWL_EXSTYLE) & Native.WS_EX_TRANSPARENT) != 0) return true;
            // Windows on other virtual desktops and suspended store apps are "cloaked": visible on paper only.
            if (Native.DwmGetWindowAttribute(window, Native.DWMWA_CLOAKED, out int cloaked, sizeof(int)) == 0 && cloaked != 0) return true;
            Rectangle bounds = BoundsOf(window);
            if (bounds is { Width: > 1, Height: > 1 }) result.Add(bounds);
            return true;
        }, IntPtr.Zero);
        return result;
    }
}
