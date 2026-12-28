using System.ComponentModel;
using System.Diagnostics;
using System.IO;
using System.Reflection;

namespace ClipVanish.Platform;

/// <summary>
/// Replaces the program file. A running program cannot do that itself, so the downloaded file does
/// it: it is started, waits for the old version to end, copies itself over the old file and starts
/// that. Until then the old version is untouched. The file keeps its name and place, so that
/// shortcuts and the autostart still work.
/// </summary>
internal static class UpdateInstaller
{
    public const string InstallArgument = "--install-update";
    public const string DoneArgument = "--updated";
    public const string FailedArgument = "--update-failed";
    private const string ReadyEvent = @"Local\ClipVanish.UpdateReady";

    private static readonly string Folder = Path.Combine(
        Environment.GetFolderPath(Environment.SpecialFolder.ApplicationData), "ClipVanish", "update");

    public static string DownloadPath { get; } = Path.Combine(Folder, "ClipVanish-Update.exe");

    /// <summary>Which of the release files this is, set by build.sh. Empty for other builds.</summary>
    public static string Variant { get; } = Assembly.GetExecutingAssembly()
        .GetCustomAttributes<AssemblyMetadataAttribute>().FirstOrDefault(a => a.Key == "ReleaseVariant")?.Value ?? "";

    public static Version CurrentVersion { get; } = Assembly.GetExecutingAssembly().GetName().Version is { } version
        ? new Version(version.Major, version.Minor, version.Build) : new Version(0, 0, 0);

    private static string NewPath(string program) => program + ".new";

    /// <summary>False if the program is in a folder that only administrators may change, for example.</summary>
    public static bool CanReplaceProgram()
    {
        if (Environment.ProcessPath is not { } program) return false;
        try
        {
            using var test = new FileStream(NewPath(program), FileMode.Create, FileAccess.Write, FileShare.None, 1, FileOptions.DeleteOnClose);
            return true;
        }
        catch (Exception e) when (IsFileError(e))
        {
            return false;
        }
    }

    /// <summary>Starts the downloaded file. Afterwards the caller has to exit.</summary>
    /// <returns>False if the new version does not run on this PC. Then nothing has changed.</returns>
    public static async Task<bool> HandOverAsync()
    {
        using var ready = new EventWaitHandle(false, EventResetMode.ManualReset, ReadyEvent);
        using Process? installer = Process.Start(new ProcessStartInfo(DownloadPath)
        {
            ArgumentList = { InstallArgument, Environment.ProcessPath!, Environment.ProcessId.ToString() },
        });
        if (installer is null) return false;
        // No time limit: a virus scanner may take a while with a new file.
        return await Task.Run(() =>
        {
            while (!ready.WaitOne(200))
                if (installer.HasExited) return ready.WaitOne(0);
            return true;
        });
    }

    /// <summary>Runs in the downloaded file.</summary>
    public static void Install(string program, int oldProcess)
    {
        // Never replace anything but ClipVanish.
        if (!File.Exists(program) || FileVersionInfo.GetVersionInfo(program).ProductName != "ClipVanish") return;
        try
        {
            using Process old = Process.GetProcessById(oldProcess);
            SignalReady();
            if (!old.WaitForExit(TimeSpan.FromMinutes(1))) return;
        }
        catch (ArgumentException)
        {
            // It has already ended.
        }
        bool done = Replace(program);
        using Process? started = Process.Start(new ProcessStartInfo(program)
        {
            ArgumentList = { Autostart.BackgroundArgument, done ? DoneArgument : FailedArgument },
        });
    }

    private static void SignalReady()
    {
        if (!EventWaitHandle.TryOpenExisting(ReadyEvent, out EventWaitHandle? ready)) return;
        using (ready) ready.Set();
    }

    private static bool Replace(string program)
    {
        for (int attempt = 0; attempt < 20; attempt++)
        {
            // Windows or a virus scanner may hold the file for a moment after the program has ended.
            if (attempt > 0) Thread.Sleep(500);
            try
            {
                // Copy first and swap then: a full disk must not leave half a program behind.
                File.Copy(Environment.ProcessPath!, NewPath(program), overwrite: true);
                File.Move(NewPath(program), program, overwrite: true);
                return true;
            }
            catch (Exception e) when (IsFileError(e)) { }
        }
        TryDelete(NewPath(program));
        return false;
    }

    /// <summary>Removes the downloaded file. It may still be ending right after an update.</summary>
    public static async Task CleanUpAsync()
    {
        for (int attempt = 0; attempt < 10; attempt++)
        {
            if (TryDelete(DownloadPath)) break;
            await Task.Delay(500);
        }
        TryDelete(DownloadPath + ".part");
        try
        {
            // Not recursive: anything else in there is not ours.
            if (Directory.Exists(Folder)) Directory.Delete(Folder);
        }
        catch (Exception e) when (IsFileError(e)) { }
    }

    private static bool TryDelete(string path)
    {
        try
        {
            if (File.Exists(path)) File.Delete(path);
            return true;
        }
        catch (Exception e) when (IsFileError(e))
        {
            return false;
        }
    }

    public static bool IsFileError(Exception e) =>
        e is IOException or UnauthorizedAccessException or System.Security.SecurityException;
}
