using System.Drawing;

namespace ClipVanish.Core;

public static class Geometry
{
    /// <summary>Rectangle between two pixels, both included, limited to <paramref name="bounds"/>.</summary>
    public static Rectangle Between(Point a, Point b, Rectangle bounds)
    {
        var rect = Rectangle.FromLTRB(Math.Min(a.X, b.X), Math.Min(a.Y, b.Y), Math.Max(a.X, b.X) + 1, Math.Max(a.Y, b.Y) + 1);
        return Rectangle.Intersect(rect, bounds);
    }

    /// <summary>Splits everything in <paramref name="area"/> outside of <paramref name="hole"/> into rectangles that do not overlap.</summary>
    public static IEnumerable<Rectangle> Around(Rectangle hole, Rectangle area)
    {
        hole = Rectangle.Intersect(hole, area);
        if (hole.IsEmpty) return [area];
        Rectangle[] parts =
        [
            Rectangle.FromLTRB(area.Left, area.Top, area.Right, hole.Top),
            Rectangle.FromLTRB(area.Left, hole.Top, hole.Left, hole.Bottom),
            Rectangle.FromLTRB(hole.Right, hole.Top, area.Right, hole.Bottom),
            Rectangle.FromLTRB(area.Left, hole.Bottom, area.Right, area.Bottom),
        ];
        return parts.Where(part => part is { Width: > 0, Height: > 0 });
    }

    /// <summary>The topmost window under the pointer, or the monitor if there is none.</summary>
    public static Rectangle Pick(IEnumerable<Rectangle> windowsTopFirst, Rectangle monitor, Point pointer)
    {
        foreach (Rectangle window in windowsTopFirst)
            if (window.Contains(pointer)) return window;
        return monitor;
    }

    public static bool IsDrag(Point start, Point current, int threshold) =>
        Math.Abs(start.X - current.X) >= threshold || Math.Abs(start.Y - current.Y) >= threshold;
}
