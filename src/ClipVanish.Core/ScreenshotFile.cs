using System.Globalization;
using System.Text.RegularExpressions;

namespace ClipVanish.Core;

/// <summary>Optional copy of a screenshot as a file. Existing files are never replaced.</summary>
public static partial class ScreenshotFile
{
    /// <summary>The chosen folder, or <c>Pictures\ClipVanish</c> if there is none.</summary>
    public static string FolderFor(AppSettings settings, string pictures) =>
        Path.IsPathFullyQualified(settings.SaveFolder) ? settings.SaveFolder : Path.Combine(pictures, "ClipVanish");

    /// <returns>The full path of the new file.</returns>
    public static string Save(string folder, DateTime time, ReadOnlySpan<byte> png)
    {
        Directory.CreateDirectory(folder);
        string name = "Screenshot " + time.ToString("yyyy-MM-dd HH-mm-ss", CultureInfo.InvariantCulture);
        for (int number = 1; ; number++)
        {
            string path = Path.Combine(folder, number == 1 ? $"{name}.png" : $"{name} ({number}).png");
            FileStream file;
            try
            {
                file = new FileStream(path, FileMode.CreateNew, FileAccess.Write);
            }
            catch (IOException) when (File.Exists(path))
            {
                // Two screenshots within one second.
                continue;
            }
            try
            {
                using (file) file.Write(PngTag.AddTo(png));
                return path;
            }
            catch
            {
                // Disk full or network gone: do not leave half an image behind.
                File.Delete(path);
                throw;
            }
        }
    }

    /// <summary>
    /// Screenshots in this folder that have not been changed for the given number of days. Other
    /// files, renamed ones and subfolders are left out.
    /// </summary>
    /// <param name="days">0 means that nothing expires.</param>
    public static IReadOnlyList<string> FindExpired(string folder, DateTime nowUtc, int days)
    {
        var expired = new List<string>();
        if (days <= 0 || !Directory.Exists(folder)) return expired;
        try
        {
            foreach (FileInfo file in new DirectoryInfo(folder).EnumerateFiles("Screenshot *.png"))
                if (file.LastWriteTimeUtc < nowUtc.AddDays(-days) && OwnName().IsMatch(file.Name) && HasTag(file))
                    expired.Add(file.FullName);
        }
        catch (Exception e) when (IsAccessError(e)) { }
        return expired;
    }

    /// <summary>Files that cannot be deleted now, for example because they are open, get another chance next time.</summary>
    /// <returns>Number of deleted files.</returns>
    public static int DeleteExpired(string folder, DateTime nowUtc, int days)
    {
        int deleted = 0;
        foreach (string path in FindExpired(folder, nowUtc, days))
        {
            try
            {
                File.Delete(path);
                deleted++;
            }
            catch (Exception e) when (IsAccessError(e)) { }
        }
        return deleted;
    }

    private static bool HasTag(FileInfo file)
    {
        try
        {
            using FileStream stream = file.OpenRead();
            return PngTag.IsIn(stream);
        }
        catch (Exception e) when (IsAccessError(e))
        {
            return false;
        }
    }

    private static bool IsAccessError(Exception e) =>
        e is IOException or UnauthorizedAccessException or System.Security.SecurityException;

    [GeneratedRegex(@"^Screenshot \d{4}-\d\d-\d\d \d\d-\d\d-\d\d( \(\d+\))?\.png$", RegexOptions.CultureInvariant)]
    private static partial Regex OwnName();
}
