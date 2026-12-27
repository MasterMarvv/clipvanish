using System.Buffers.Binary;
using System.Drawing;
using ClipVanish.Core;

namespace ClipVanish.Tests;

public class CountdownTests
{
    private long _now = 1_000_000;

    [Fact]
    public void RunsOut()
    {
        var countdown = new Countdown(() => _now);
        Assert.False(countdown.IsDue);

        countdown.Start(TimeSpan.FromSeconds(90));
        Assert.Equal(90, countdown.SecondsLeft);
        Assert.Equal(1, countdown.Fraction);

        _now += 45_001;
        Assert.Equal(45, countdown.SecondsLeft);
        _now += 44_998;
        Assert.False(countdown.IsDue);
        Assert.Equal(1, countdown.SecondsLeft);
        _now += 1;
        Assert.True(countdown.IsDue);
        Assert.Equal(0, countdown.Fraction);
    }

    [Fact]
    public void IsDueAfterLongSleep()
    {
        var countdown = new Countdown(() => _now);
        countdown.Start(TimeSpan.FromSeconds(90));
        _now += 8 * 3600 * 1000;
        Assert.True(countdown.IsDue);
        Assert.Equal(0, countdown.MillisecondsLeft);
    }

    [Fact]
    public void NewScreenshotStartsAgainAndStopMeansNeverDue()
    {
        var countdown = new Countdown(() => _now);
        countdown.Start(TimeSpan.FromSeconds(10));
        _now += 9_000;
        countdown.Start(TimeSpan.FromSeconds(10));
        _now += 9_000;
        Assert.False(countdown.IsDue);
        countdown.Stop();
        _now += 9_000;
        Assert.False(countdown.IsDue);
    }
}

public class ClipMarkerTests
{
    private static readonly DateTimeOffset Now = new(2030, 1, 2, 3, 4, 5, TimeSpan.Zero);

    [Fact]
    public void SurvivesTheClipboardEvenWithPadding()
    {
        ClipMarker marker = ClipMarker.Create(Now, TimeSpan.FromSeconds(90));
        byte[] padded = [.. marker.ToBytes(), 1, 2, 3, 4, 5, 6, 7, 8];
        Assert.True(ClipMarker.TryRead(padded, out ClipMarker read));
        Assert.Equal(marker, read);
    }

    [Fact]
    public void RejectsForeignData()
    {
        Assert.False(ClipMarker.TryRead([], out _));
        Assert.False(ClipMarker.TryRead(new byte[31], out _));
        byte[] garbage = Enumerable.Repeat((byte)0xFF, 32).ToArray();
        Assert.False(ClipMarker.TryRead(garbage, out _));
        BinaryPrimitives.WriteInt64LittleEndian(garbage.AsSpan(16), long.MaxValue);
        BinaryPrimitives.WriteInt64LittleEndian(garbage.AsSpan(24), 1000);
        Assert.False(ClipMarker.TryRead(garbage, out _));
    }

    [Theory]
    [InlineData(0, 90)]
    [InlineData(60, 30)]
    [InlineData(90, 0)]
    [InlineData(5000, 0)]
    // System clock was set back: delete at once rather than wait for hours.
    [InlineData(-3600, 0)]
    public void KnowsTimeLeft(int secondsLater, int expected)
    {
        ClipMarker marker = ClipMarker.Create(Now, TimeSpan.FromSeconds(90));
        Assert.Equal(TimeSpan.FromSeconds(expected), marker.Left(Now.AddSeconds(secondsLater)));
    }
}

public class DibEncoderTests
{
    [Fact]
    public void WritesBottomUpRowsWithPadding()
    {
        // 3 pixels are 9 bytes: source stride 16, target stride 12.
        const int width = 3, height = 2, stride = 16;
        var source = new byte[stride + width * 3];
        for (int i = 0; i < 9; i++)
        {
            source[i] = (byte)(10 + i);
            source[stride + i] = (byte)(50 + i);
        }
        byte[] dib = DibEncoder.FromBgr24(source, width, height, stride);

        Assert.Equal(40 + 24, dib.Length);
        Assert.Equal(40, BitConverter.ToInt32(dib, 0));
        Assert.Equal(width, BitConverter.ToInt32(dib, 4));
        Assert.Equal(height, BitConverter.ToInt32(dib, 8));
        Assert.Equal(24, BitConverter.ToInt16(dib, 14));
        Assert.Equal(24, BitConverter.ToInt32(dib, 20));
        Assert.Equal(source[stride..(stride + 9)], dib[40..49]);
        Assert.Equal(new byte[3], dib[49..52]);
        Assert.Equal(source[..9], dib[52..61]);
    }

    [Fact]
    public void RejectsImpossibleSizes()
    {
        Assert.ThrowsAny<ArgumentException>(() => DibEncoder.FromBgr24([], 0, 1, 4));
        Assert.ThrowsAny<ArgumentException>(() => DibEncoder.FromBgr24(new byte[4], 2, 1, 4));
    }
}

public class GeometryTests
{
    private static readonly Rectangle Screen = new(0, 0, 100, 100);

    [Theory]
    [InlineData(10, 20, 30, 50)]
    [InlineData(30, 50, 10, 20)]
    [InlineData(10, 50, 30, 20)]
    public void DragDirectionDoesNotMatter(int ax, int ay, int bx, int by) =>
        Assert.Equal(new Rectangle(10, 20, 21, 31), Geometry.Between(new Point(ax, ay), new Point(bx, by), Screen));

    [Fact]
    public void StaysInsideTheScreen()
    {
        Assert.Equal(Screen, Geometry.Between(new Point(-5, -5), new Point(500, 500), Screen));
        Assert.Equal(new Rectangle(99, 99, 1, 1), Geometry.Between(new Point(99, 99), new Point(100, 100), Screen));
    }

    [Theory]
    [InlineData(10, 10, 20, 20)]
    [InlineData(0, 0, 100, 100)]
    [InlineData(0, 0, 30, 100)]
    [InlineData(-10, 90, 50, 50)]
    [InlineData(200, 200, 5, 5)]
    [InlineData(0, 0, 0, 0)]
    public void SurroundsSelectionWithoutGapsOrOverlaps(int x, int y, int width, int height)
    {
        var hole = new Rectangle(x, y, width, height);
        Rectangle[] parts = Geometry.Around(hole, Screen).ToArray();
        for (int px = 0; px < 100; px++)
            for (int py = 0; py < 100; py++)
                Assert.Equal(hole.Contains(px, py) ? 0 : 1, parts.Count(part => part.Contains(px, py)));
    }

    [Fact]
    public void PicksTopmostWindowOrMonitor()
    {
        Rectangle[] windows = [new(10, 10, 20, 20), new(0, 0, 50, 50)];
        Assert.Equal(windows[0], Geometry.Pick(windows, Screen, new Point(15, 15)));
        Assert.Equal(windows[1], Geometry.Pick(windows, Screen, new Point(40, 40)));
        Assert.Equal(Screen, Geometry.Pick(windows, Screen, new Point(80, 80)));
    }
}
