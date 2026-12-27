using System.Buffers.Binary;
using System.Globalization;
using System.IO.Compression;
using ClipVanish.Core;

namespace ClipVanish.Tests;

public sealed class ScreenshotFileTests : IDisposable
{
    private static readonly DateTime Time = new(2030, 1, 2, 13, 4, 5);
    private static readonly DateTime Now = new(2030, 2, 1, 12, 0, 0, DateTimeKind.Utc);
    // One black pixel.
    private static readonly byte[] Png = Convert.FromBase64String(
        "iVBORw0KGgoAAAANSUhEUgAAAAEAAAABCAAAAAA6fptVAAAACklEQVR4nGNgAAAAAgABSK+kcQAAAABJRU5ErkJggg==");
    private readonly string _root = Path.Combine(Path.GetTempPath(), "clipvanish-" + Guid.NewGuid());

    public void Dispose()
    {
        if (Directory.Exists(_root)) Directory.Delete(_root, recursive: true);
    }

    /// <summary>Saves a screenshot and pretends that this happened some days ago.</summary>
    private string SaveOld(double days, int second = 0, string sub = "")
    {
        string path = ScreenshotFile.Save(Path.Combine(_root, sub), Time.AddSeconds(second), Png);
        File.SetLastWriteTimeUtc(path, Now.AddDays(-days));
        return path;
    }

    private string Rename(string path, string name)
    {
        string renamed = Path.Combine(_root, name);
        File.Move(path, renamed);
        return renamed;
    }

    [Fact]
    public void CreatesFolderAndNeverOverwrites()
    {
        string folder = Path.Combine(_root, "new", "folder");
        string[] paths = [.. Enumerable.Range(1, 3).Select(i => ScreenshotFile.Save(folder, Time, [.. Png, (byte)i]))];

        Assert.Equal(
            ["Screenshot 2030-01-02 13-04-05.png", "Screenshot 2030-01-02 13-04-05 (2).png", "Screenshot 2030-01-02 13-04-05 (3).png"],
            paths.Select(Path.GetFileName));
        for (int i = 0; i < 3; i++) Assert.Equal(i + 1, File.ReadAllBytes(paths[i])[^1]);
    }

    [Fact]
    public void NameDoesNotDependOnTheCalendar()
    {
        CultureInfo before = CultureInfo.CurrentCulture;
        try
        {
            CultureInfo.CurrentCulture = CultureInfo.GetCultureInfo("th-TH");
            Assert.Contains("2030-01-02", ScreenshotFile.Save(_root, Time, Png));
        }
        finally { CultureInfo.CurrentCulture = before; }
    }

    [Fact]
    public void ReportsUnusableFolder()
    {
        Directory.CreateDirectory(_root);
        string file = Path.Combine(_root, "file");
        File.WriteAllText(file, "");
        Assert.ThrowsAny<IOException>(() => ScreenshotFile.Save(Path.Combine(file, "sub"), Time, Png));
    }

    [Fact]
    public void UsesDefaultFolderUnlessAFullPathIsSet()
    {
        string standard = Path.Combine("pictures", "ClipVanish");
        Assert.Equal(standard, ScreenshotFile.FolderFor(new AppSettings(), "pictures"));
        Assert.Equal(standard, ScreenshotFile.FolderFor(new AppSettings { SaveFolder = "relative" }, "pictures"));
        Assert.Equal(_root, ScreenshotFile.FolderFor(new AppSettings { SaveFolder = _root }, "pictures"));
    }

    [Fact]
    public void SavedFileIsStillAValidPng()
    {
        byte[] file = File.ReadAllBytes(ScreenshotFile.Save(_root, Time, Png));
        Assert.Equal(Png[..8], file[..8]);
        var chunks = new List<string>();
        for (int at = 8; at < file.Length;)
        {
            int length = BinaryPrimitives.ReadInt32BigEndian(file.AsSpan(at));
            chunks.Add(System.Text.Encoding.ASCII.GetString(file, at + 4, 4));
            // The zlib format has no CRC-32, but gzip ends with one.
            using var zipped = new MemoryStream();
            using (var gzip = new GZipStream(zipped, CompressionLevel.Fastest, leaveOpen: true)) gzip.Write(file, at + 4, length + 4);
            uint expected = BinaryPrimitives.ReadUInt32LittleEndian(zipped.ToArray().AsSpan(^8..));
            Assert.Equal(expected, BinaryPrimitives.ReadUInt32BigEndian(file.AsSpan(at + 8 + length)));
            at += length + 12;
        }
        Assert.Equal(["IHDR", "tEXt", "IDAT", "IEND"], chunks);
    }

    [Fact]
    public void DeletesOnlyWhatIsOldEnough()
    {
        string old = SaveOld(7.01, 1), sameSecond = SaveOld(8, 1), recent = SaveOld(6.99, 2), future = SaveOld(-1, 3);

        Assert.Equal(2, ScreenshotFile.DeleteExpired(_root, Now, 7));
        Assert.False(File.Exists(old) || File.Exists(sameSecond));
        Assert.True(File.Exists(recent) && File.Exists(future));
    }

    [Fact]
    public void NeverDeletesAnythingElse()
    {
        // Same name, but saved by another program.
        string foreign = Path.Combine(_root, "Screenshot 2020-01-02 03-04-05.png");
        Directory.CreateDirectory(_root);
        File.WriteAllBytes(foreign, Png);
        File.SetLastWriteTimeUtc(foreign, Now.AddDays(-99));
        string empty = Path.Combine(_root, "Screenshot 2020-01-02 03-04-06.png");
        File.WriteAllBytes(empty, []);
        File.SetLastWriteTimeUtc(empty, Now.AddDays(-99));

        string[] kept =
        [
            foreign,
            empty,
            Rename(SaveOld(99, 1), "Invoice.png"),
            Rename(SaveOld(99, 2), "Screenshot 2030-01-02 13-04-05 important.png"),
            Rename(SaveOld(99, 3), "Screenshot of the error.png"),
            SaveOld(99, 4, "subfolder"),
        ];
        Assert.Equal(0, ScreenshotFile.DeleteExpired(_root, Now, 1));
        Assert.All(kept, path => Assert.True(File.Exists(path), path));
    }

    [Theory]
    [InlineData(0)]
    [InlineData(-5)]
    public void NeverMeansNever(int days)
    {
        SaveOld(5000);
        Assert.Empty(ScreenshotFile.FindExpired(_root, Now, days));
    }

    [Fact]
    public void MissingFolderIsNoProblem() => Assert.Equal(0, ScreenshotFile.DeleteExpired(Path.Combine(_root, "gone"), Now, 1));
}
